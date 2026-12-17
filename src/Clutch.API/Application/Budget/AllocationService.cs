using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Categories;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

public sealed record AllocationResult(int Changed, int Unchanged);

public sealed class AllocationService(
    AppDbContext dbContext,
    CategoryNodeService categories,
    CategorisationWork work,
    CategorisationSignal signal,
    TimeProvider timeProvider,
    ILogger<AllocationService> logger)
{
    public const int MaximumTransactions = 500;
    public const string UnallocatedName = "Unallocated";

    public async Task<AllocationResult> AllocateAsync(
        string ownerUserId,
        IReadOnlyList<Guid>? transactionIds,
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        var startedAt = BudgetReviewMetrics.Start();
        try
        {
            var ids = Validate(transactionIds);
            var tree = await categories.GetTreeAsync(ownerUserId, cancellationToken);
            var paths = Paths(tree);
            if (categoryId is { } destination && !paths.ContainsKey(destination))
            {
                throw CategoryNotFound();
            }

            var newPath = categoryId is { } target ? paths[target] : UnallocatedName;
            await work.EnsureStateAsync(ownerUserId, cancellationToken);
            var strategy = dbContext.Database.CreateExecutionStrategy();
            var (changed, unchanged, corrected) = await strategy.ExecuteAsync(
                () => ApplyAsync(ownerUserId, ids, categoryId, paths, newPath, cancellationToken));
            if (changed > 0)
            {
                foreach (var stage in corrected)
                {
                    CategorisationMetrics.Correction(stage);
                }

                // Immediate re-evaluation starts now, outside this request (FR-043, FR-061).
                signal.Raise(ownerUserId, "manual");
            }

            BudgetReviewMetrics.Record("allocate", "success", startedAt);
            return new AllocationResult(changed, unchanged);
        }
        catch (ApiProblemException exception)
        {
            BudgetReviewMetrics.Record(
                "allocate",
                exception.StatusCode == StatusCodes.Status404NotFound ? "not_found" : "invalid",
                startedAt);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            BudgetReviewMetrics.Record("allocate", "error", startedAt);
            logger.LogError(new RedactedException(exception), "Transactions could not be allocated.");
            throw;
        }
    }

    // The change, its audit rows, the pending work and the signal revision commit together.
    private async Task<(int Changed, int Unchanged, List<AutomaticStage> Corrected)> ApplyAsync(
        string ownerUserId,
        List<Guid> ids,
        Guid? categoryId,
        Dictionary<Guid, string> paths,
        string newPath,
        CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var owned = dbContext.Transactions.Where(row => ids.Contains(row.Id)
            && dbContext.Accounts.Any(account => account.Id == row.AccountId && account.OwnerUserId == ownerUserId));
        // A no-op update locks the rows, so the engine cannot change one between the read and the save.
        await owned.ExecuteUpdateAsync(
            setters => setters.SetProperty(row => row.AllocationVersion, row => row.AllocationVersion),
            cancellationToken);
        var rows = await owned.ToListAsync(cancellationToken);

        var missing = ids.Except(rows.Select(row => row.Id)).ToList();
        if (missing.Count > 0)
        {
            throw new ApiProblemException(
                StatusCodes.Status404NotFound,
                "Transaction not found.",
                "Some transactions do not exist or are not available to this user.",
                new Dictionary<string, string[]>
                {
                    ["transactionIds"] = missing
                        .Select(id => $"Transaction {id} does not exist or is not available to this user.")
                        .ToArray(),
                });
        }

        var now = timeProvider.GetUtcNow();
        var changed = new List<Transaction>(rows.Count);
        var corrected = new List<AutomaticStage>();
        foreach (var row in rows.OrderBy(row => row.TransactionDate).ThenBy(row => row.Sequence))
        {
            var previous = row.CategoryNodeId;
            var automatic = row.AutomaticStage;
            if (!row.AllocateManually(categoryId, now))
            {
                continue;
            }

            changed.Add(row);
            // Confirming an automatic category moves nothing, so it has no audit row.
            if (previous == categoryId)
            {
                continue;
            }

            if (automatic is { } stage)
            {
                corrected.Add(stage);
            }

            var previousPath = previous is { } old && paths.TryGetValue(old, out var path) ? path : UnallocatedName;
            dbContext.Audits.Add(CategorisationAuditWriter.ManualAllocation(
                ownerUserId, now, row, previousPath, newPath, automatic));
        }

        if (changed.Count == 0)
        {
            return (0, rows.Count, corrected);
        }

        work.AddKeys(ownerUserId, changed);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (categoryId is not null && IsForeignKeyViolation(exception))
        {
            // The destination category was deleted after it was checked.
            throw CategoryNotFound();
        }

        await work.RecordSignalChangeAsync(ownerUserId, manualAction: true, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (changed.Count, rows.Count - changed.Count, corrected);
    }

    // Category id to its path ("Food > Groceries"), built from the owner's tree.
    internal static Dictionary<Guid, string> Paths(IReadOnlyList<CategoryNodeItem> tree)
    {
        var byId = tree.ToDictionary(item => item.Node.Id, item => item.Node);
        var paths = new Dictionary<Guid, string>(tree.Count);
        foreach (var item in tree)
        {
            var names = new List<string>();
            var current = item.Node;
            while (true)
            {
                names.Add(current.Name);
                if (current.ParentId is not { } parentId || !byId.TryGetValue(parentId, out var parent))
                {
                    break;
                }

                current = parent;
            }

            names.Reverse();
            paths[item.Node.Id] = string.Join(" > ", names);
        }

        return paths;
    }

    internal static bool IsForeignKeyViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 547 };

    private static List<Guid> Validate(IReadOnlyList<Guid>? ids)
    {
        string? message = null;
        if (ids is null || ids.Count == 0)
        {
            message = "Select at least one transaction.";
        }
        else if (ids.Count > MaximumTransactions)
        {
            message = "Select 500 or fewer transactions.";
        }
        else if (ids.Distinct().Count() != ids.Count)
        {
            message = "Each transaction can be selected once.";
        }

        return message is null
            ? [.. ids!]
            : throw new ApiProblemException(
                StatusCodes.Status400BadRequest,
                "The transactions are invalid.",
                message,
                new Dictionary<string, string[]> { ["transactionIds"] = [message] });
    }

    private static ApiProblemException CategoryNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Category not found.",
            "The category does not exist or is not available to this user.",
            new Dictionary<string, string[]>
            {
                ["categoryId"] = ["The category does not exist or is not available to this user."],
            });
}

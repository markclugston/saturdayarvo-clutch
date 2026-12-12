using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Categories;
using Clutch.API.Domain.Audit;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

public sealed record AllocationResult(int Changed, int Unchanged);

public sealed class AllocationService(
    AppDbContext dbContext,
    CategoryNodeService categories,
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

            var rows = await (
                from transaction in dbContext.Transactions
                join account in dbContext.Accounts on transaction.AccountId equals account.Id
                where account.OwnerUserId == ownerUserId && ids.Contains(transaction.Id)
                select transaction)
                .ToListAsync(cancellationToken);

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

            var newPath = categoryId is { } target ? paths[target] : UnallocatedName;
            var now = timeProvider.GetUtcNow();
            var changed = 0;
            foreach (var row in rows.OrderBy(row => row.TransactionDate).ThenBy(row => row.Sequence))
            {
                var previous = row.CategoryNodeId;
                if (!row.Allocate(categoryId))
                {
                    continue;
                }

                changed++;
                var previousPath = previous is { } old && paths.TryGetValue(old, out var path) ? path : UnallocatedName;
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    now,
                    "TransactionAllocate",
                    $"Transaction {row.Description} ({row.TransactionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}, "
                    + $"{row.Amount.ToString("0.############################", CultureInfo.InvariantCulture)}) "
                    + $"was moved from {previousPath} to {newPath}."));
            }

            if (changed > 0)
            {
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (categoryId is not null && IsForeignKeyViolation(exception))
                {
                    // The destination category was deleted after it was checked.
                    throw CategoryNotFound();
                }
            }

            BudgetReviewMetrics.Record("allocate", "success", startedAt);
            return new AllocationResult(changed, rows.Count - changed);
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

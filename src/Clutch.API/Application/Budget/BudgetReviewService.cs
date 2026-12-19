using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Categories;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Budget;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

public sealed record BudgetCategorySummary(
    Guid Id,
    Guid? ParentId,
    string Name,
    int Depth,
    string OwnTotal,
    int OwnCount,
    string Total,
    int Count,
    string? Budget);

public sealed record BudgetUnallocatedSummary(string Total, int Count);

public sealed record BudgetMonthSummary(
    string Month,
    BudgetUnallocatedSummary Unallocated,
    IReadOnlyList<BudgetCategorySummary> Categories);

public sealed record BudgetTransactionItem(
    Guid Id,
    string TransactionDate,
    string Description,
    string Amount,
    string AccountDescription,
    Guid? CategoryId,
    string? Allocation,
    int? ConfidencePercent,
    IReadOnlyList<TransactionNoteItem> Notes,
    IReadOnlyList<string> NoteCoverages);

public sealed class BudgetReviewService(AppDbContext dbContext, CategoryNodeService categories)
{
    public const string UnallocatedKey = "unallocated";

    public static BudgetMonth ParseMonth(string? text) =>
        BudgetMonth.TryParse(text, out var month)
            ? month
            : throw new ApiProblemException(
                StatusCodes.Status400BadRequest,
                "The month is invalid.",
                "Enter a month as YYYY-MM.",
                new Dictionary<string, string[]> { ["month"] = ["Enter a month as YYYY-MM."] });

    public static string FormatAmount(decimal amount) =>
        amount.ToString("F2", CultureInfo.InvariantCulture);

    public async Task<BudgetMonthSummary> GetMonthAsync(
        string ownerUserId,
        string? monthText,
        CancellationToken cancellationToken)
    {
        var month = ParseMonth(monthText);
        var tree = await categories.GetTreeAsync(ownerUserId, cancellationToken);

        var outgoing = OwnerOutgoing(ownerUserId, month);
        var spend = await outgoing
            .GroupBy(row => row.CategoryNodeId)
            .Select(group => new { CategoryNodeId = group.Key, Total = group.Sum(item => item.Amount), Count = group.Count() })
            .ToListAsync(cancellationToken);

        var budgets = await (
            from budget in dbContext.CategoryBudgets.AsNoTracking()
            join node in dbContext.CategoryNodes on budget.CategoryNodeId equals node.Id
            where node.OwnerUserId == ownerUserId
            select new { budget.CategoryNodeId, budget.Amount })
            .ToDictionaryAsync(item => item.CategoryNodeId, item => item.Amount, cancellationToken);

        var own = spend
            .Where(item => item.CategoryNodeId is not null)
            .ToDictionary(item => item.CategoryNodeId!.Value, item => new OwnSpend(item.Total, item.Count));
        var totals = MonthlyCategoryTotals.Compute(
            tree.Select(item => new CategoryNodeRef(item.Node.Id, item.Node.ParentId)).ToList(),
            own);
        var unallocated = spend.SingleOrDefault(item => item.CategoryNodeId is null);

        return new BudgetMonthSummary(
            month.ToString(),
            new BudgetUnallocatedSummary(FormatAmount(unallocated?.Total ?? 0m), unallocated?.Count ?? 0),
            tree.Select(item =>
            {
                var total = totals[item.Node.Id];
                return new BudgetCategorySummary(
                    item.Node.Id,
                    item.Node.ParentId,
                    item.Node.Name,
                    item.Depth,
                    FormatAmount(total.OwnTotal),
                    total.OwnCount,
                    FormatAmount(total.Total),
                    total.Count,
                    budgets.TryGetValue(item.Node.Id, out var amount) ? FormatAmount(amount) : null);
            }).ToList());
    }

    public async Task<IReadOnlyList<BudgetTransactionItem>> GetTransactionsAsync(
        string ownerUserId,
        string? monthText,
        string? categoryText,
        CancellationToken cancellationToken)
    {
        var month = ParseMonth(monthText);
        Guid? categoryId = null;
        var unallocated = string.Equals(categoryText, UnallocatedKey, StringComparison.Ordinal);
        if (!unallocated)
        {
            categoryId = Guid.TryParse(categoryText, out var parsed)
                ? parsed
                : throw new ApiProblemException(
                    StatusCodes.Status400BadRequest,
                    "The category is invalid.",
                    "Choose a category.",
                    new Dictionary<string, string[]> { ["category"] = ["Choose a category."] });
        }

        var query = OwnerOutgoing(ownerUserId, month);
        if (unallocated)
        {
            query = query.Where(row => row.CategoryNodeId == null);
        }
        else
        {
            var tree = await categories.GetTreeAsync(ownerUserId, cancellationToken);
            if (tree.All(item => item.Node.Id != categoryId))
            {
                throw new ApiProblemException(
                    StatusCodes.Status404NotFound,
                    "Category not found.",
                    "The category does not exist or is not available to this user.");
            }

            // Its own transactions only; a subcategory's are listed under the subcategory (FR-013).
            query = query.Where(row => row.CategoryNodeId == categoryId);
        }

        var rows = await query
            .OrderByDescending(row => row.TransactionDate)
            .ThenByDescending(row => row.Sequence)
            .ThenBy(row => row.Id)
            .Select(row => new
            {
                row.Id,
                row.TransactionDate,
                row.Description,
                row.Amount,
                row.AccountDescription,
                row.CategoryNodeId,
                row.AllocationSource,
                row.AutomaticStage,
                row.AutomaticConfidence,
                row.DescriptionKey,
                row.MerchantKey,
            })
            .ToListAsync(cancellationToken);

        var notes = await NotesAsync(
            ownerUserId,
            rows.Select(row => row.Id).ToList(),
            rows.Select(row => row.DescriptionKey).OfType<string>().Where(key => key.Length > 0).Distinct().ToList(),
            rows.Select(row => row.MerchantKey).OfType<string>().Distinct().ToList(),
            cancellationToken);

        return rows.Select(row =>
        {
            // The initial choice first, which is also the order the notes show in (FR-005).
            var coverages = TransactionNote.CoveragesFor(row.DescriptionKey, row.MerchantKey);
            return new BudgetTransactionItem(
                row.Id,
                row.TransactionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.Description,
                FormatAmount(row.Amount),
                row.AccountDescription,
                row.CategoryNodeId,
                row.AllocationSource?.ToString(),
                ConfidencePercent(row.AllocationSource, row.AutomaticStage, row.AutomaticConfidence),
                coverages
                    .Select(coverage => notes.GetValueOrDefault(
                        (coverage, TransactionNote.KeyFor(coverage, row.Id, row.DescriptionKey, row.MerchantKey)!)))
                    .OfType<TransactionNoteItem>()
                    .ToList(),
                coverages.Select(coverage => coverage.ToString()).ToList());
        }).ToList();
    }

    // The owner's notes on any of the listed rows' keys, in one query (FR-004, FR-009).
    private async Task<Dictionary<(TransactionNoteCoverage, string), TransactionNoteItem>> NotesAsync(
        string ownerUserId,
        List<Guid> ids,
        List<string> descriptionKeys,
        List<string> merchantKeys,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var notes = await dbContext.TransactionNotes
            .AsNoTracking()
            .Where(note => note.OwnerUserId == ownerUserId
                && ((note.Coverage == TransactionNoteCoverage.Description && descriptionKeys.Contains(note.Key))
                    || (note.Coverage == TransactionNoteCoverage.Merchant && merchantKeys.Contains(note.Key))
                    || (note.TransactionId != null && ids.Contains(note.TransactionId.Value))))
            .ToListAsync(cancellationToken);
        return notes.ToDictionary(note => (note.Coverage, note.Key), TransactionNoteItem.From);
    }

    // Automatic only: 100 for steps 1 and 2, the rounded-down step 3 confidence, nothing before a
    // step 3 allocation has been rescored (FR-021).
    private static int? ConfidencePercent(AllocationSource? source, AutomaticStage? stage, decimal? confidence)
    {
        if (source != AllocationSource.Automatic || stage is null)
        {
            return null;
        }

        return stage == AutomaticStage.Ml
            ? confidence is { } value ? Confidence.Percent(value, AutomaticStage.Ml) : null
            : Confidence.Percent(1m, stage.Value);
    }

    // The owner's outgoing transactions in the month, with their account's description, from one join.
    private IQueryable<OutgoingRow> OwnerOutgoing(string ownerUserId, BudgetMonth month)
    {
        var first = month.FirstDay;
        var last = month.LastDay;
        return
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
                && transaction.Direction == TransactionDirection.Outgoing
                && transaction.TransactionDate >= first
                && transaction.TransactionDate <= last
            select new OutgoingRow { Id = transaction.Id, CategoryNodeId = transaction.CategoryNodeId, AllocationSource = transaction.AllocationSource, AutomaticStage = transaction.AutomaticStage, AutomaticConfidence = transaction.AutomaticConfidence, Amount = transaction.Amount, TransactionDate = transaction.TransactionDate, Sequence = transaction.Sequence, Description = transaction.Description, AccountDescription = account.Description, DescriptionKey = transaction.DescriptionKey, MerchantKey = transaction.MerchantKey };
    }

    private sealed class OutgoingRow { public Guid Id { get; init; } public Guid? CategoryNodeId { get; init; } public AllocationSource? AllocationSource { get; init; } public AutomaticStage? AutomaticStage { get; init; } public decimal? AutomaticConfidence { get; init; } public decimal Amount { get; init; } public DateOnly TransactionDate { get; init; } public int Sequence { get; init; } public string Description { get; init; } = ""; public string AccountDescription { get; init; } = ""; public string? DescriptionKey { get; init; } public string? MerchantKey { get; init; } }
}

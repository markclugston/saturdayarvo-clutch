using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Categories;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Budget;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

public sealed record CategoryBudgetResult(Guid CategoryId, string Amount);

public sealed class CategoryBudgetService(
    AppDbContext dbContext,
    CategoryNodeService categories,
    TimeProvider timeProvider,
    ILogger<CategoryBudgetService> logger)
{
    public async Task<CategoryBudgetResult> SetAsync(
        string ownerUserId,
        Guid categoryId,
        string? amountText,
        CancellationToken cancellationToken)
    {
        var startedAt = BudgetReviewMetrics.Start();
        try
        {
            var path = await PathAsync(ownerUserId, categoryId, cancellationToken);
            var validated = BudgetAmountValidator.Validate(amountText);
            if (validated.Amount is not { } amount)
            {
                throw new ApiProblemException(
                    StatusCodes.Status400BadRequest,
                    "The budget amount is invalid.",
                    validated.Error!,
                    new Dictionary<string, string[]> { ["amount"] = [validated.Error!] });
            }

            var now = timeProvider.GetUtcNow();
            for (var attempt = 0; ; attempt++)
            {
                var existing = await dbContext.CategoryBudgets
                    .SingleOrDefaultAsync(budget => budget.CategoryNodeId == categoryId, cancellationToken);
                var previous = existing is null ? "none" : BudgetReviewService.FormatAmount(existing.Amount);
                CategoryBudget? added = null;
                if (existing is null)
                {
                    added = new CategoryBudget(categoryId, amount, now);
                    dbContext.CategoryBudgets.Add(added);
                }
                else
                {
                    existing.Change(amount, now);
                }

                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    now,
                    "CategoryBudgetSet",
                    $"Budget for {path} was set from {previous} to {BudgetReviewService.FormatAmount(amount)}."));
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    break;
                }
                catch (DbUpdateException exception) when (added is not null && IsUniqueViolation(exception) && attempt < 2)
                {
                    // A concurrent set created the row first; reload and change it instead.
                    dbContext.ChangeTracker.Clear();
                }
                catch (DbUpdateConcurrencyException) when (attempt < 2)
                {
                    // The budget was removed after it was read; reload and set it again.
                    dbContext.ChangeTracker.Clear();
                }
                catch (DbUpdateException exception) when (AllocationService.IsForeignKeyViolation(exception))
                {
                    // The category was deleted after it was checked.
                    throw CategoryNotFound();
                }
            }

            BudgetReviewMetrics.Record("set_budget", "success", startedAt);
            return new CategoryBudgetResult(categoryId, BudgetReviewService.FormatAmount(amount));
        }
        catch (ApiProblemException exception)
        {
            RecordProblem("set_budget", exception, startedAt);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            BudgetReviewMetrics.Record("set_budget", "error", startedAt);
            logger.LogError(new RedactedException(exception), "A category budget could not be set for category {CategoryId}.", categoryId);
            throw;
        }
    }

    public async Task ClearAsync(
        string ownerUserId,
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var startedAt = BudgetReviewMetrics.Start();
        try
        {
            var path = await PathAsync(ownerUserId, categoryId, cancellationToken);
            var existing = await dbContext.CategoryBudgets
                .SingleOrDefaultAsync(budget => budget.CategoryNodeId == categoryId, cancellationToken);
            if (existing is not null)
            {
                dbContext.CategoryBudgets.Remove(existing);
                dbContext.Audits.Add(new Audit(
                    ownerUserId,
                    timeProvider.GetUtcNow(),
                    "CategoryBudgetClear",
                    $"Budget for {path} was cleared; it was {BudgetReviewService.FormatAmount(existing.Amount)}."));
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    // Another request already removed it; the outcome is the same.
                }
            }

            BudgetReviewMetrics.Record("clear_budget", "success", startedAt);
        }
        catch (ApiProblemException exception)
        {
            RecordProblem("clear_budget", exception, startedAt);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            BudgetReviewMetrics.Record("clear_budget", "error", startedAt);
            logger.LogError(new RedactedException(exception), "A category budget could not be cleared for category {CategoryId}.", categoryId);
            throw;
        }
    }

    private static void RecordProblem(string operation, ApiProblemException exception, long startedAt) =>
        BudgetReviewMetrics.Record(
            operation,
            exception.StatusCode == StatusCodes.Status404NotFound ? "not_found" : "invalid",
            startedAt);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private async Task<string> PathAsync(string ownerUserId, Guid categoryId, CancellationToken cancellationToken)
    {
        var tree = await categories.GetTreeAsync(ownerUserId, cancellationToken);
        return AllocationService.Paths(tree).TryGetValue(categoryId, out var path)
            ? path
            : throw CategoryNotFound();
    }

    private static ApiProblemException CategoryNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Category not found.",
            "The category does not exist or is not available to this user.");
}

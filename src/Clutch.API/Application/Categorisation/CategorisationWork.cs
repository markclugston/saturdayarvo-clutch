using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Categorisation;

/// <summary>
/// Records pending engine work inside the write path's own database transaction (FR-043, FR-063):
/// work items go with its SaveChanges, and the user's state row is updated last.
/// </summary>
public sealed class CategorisationWork(AppDbContext dbContext, TimeProvider timeProvider)
{
    /// <summary>Creates the user's state row on first need. Call before the write transaction.</summary>
    public async Task EnsureStateAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        if (await dbContext.CategorisationStates.AnyAsync(state => state.OwnerUserId == ownerUserId, cancellationToken))
        {
            return;
        }

        var entry = dbContext.CategorisationStates.Add(new CategorisationState(ownerUserId));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Another request created it.
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <summary>One item per distinct key pair of the changed transactions.</summary>
    public void AddKeys(string ownerUserId, IEnumerable<Transaction> changed)
    {
        var now = timeProvider.GetUtcNow();
        dbContext.CategorisationWorkItems.AddRange(changed
            .Where(row => row.DescriptionKey is not null)
            .Select(row => (row.Direction, DescriptionKey: row.DescriptionKey!, row.MerchantKey))
            .Distinct()
            .Select(key => CategorisationWorkItem.ForKeys(
                ownerUserId, key.Direction, key.DescriptionKey, key.MerchantKey, now)));
    }

    /// <summary>
    /// Records work for merchant names that rows teaching nothing have added or removed: a name seen
    /// by itself joins the longer names into one family, so their evidence changes (FR-004, FR-024).
    /// Call before saving added rows, so that the database does not yet hold them. A removal records
    /// work even when the name seems still held, because two removals at once each still see the
    /// other's row. Returns whether anything was recorded.
    /// </summary>
    public async Task<bool> AddNameChangesAsync(
        string ownerUserId,
        IEnumerable<(string? MerchantKey, string? DescriptionKey)> changed,
        bool removed,
        CancellationToken cancellationToken)
    {
        var names = changed
            .Where(row => row.MerchantKey is not null && row.DescriptionKey is not null)
            .DistinctBy(row => row.MerchantKey, StringComparer.Ordinal)
            .ToList();
        if (names.Count == 0)
        {
            return false;
        }

        var held = await (
                from transaction in dbContext.Transactions.AsNoTracking()
                join account in dbContext.Accounts on transaction.AccountId equals account.Id
                where account.OwnerUserId == ownerUserId && transaction.MerchantKey != null
                select transaction.MerchantKey!)
            .Distinct()
            .ToListAsync(cancellationToken);
        var known = held.ToHashSet(StringComparer.Ordinal);
        var leading = held.SelectMany(key => MerchantFamily.Prefixes(key).Skip(1))
            .ToHashSet(StringComparer.Ordinal);
        // A new or removed spelling can join or separate names linked to it by a cut (078 FR-005).
        var spellings = new MerchantSpellings(known);
        var joining = names
            .Where(row => (leading.Contains(row.MerchantKey!)
                    || spellings.Related(row.MerchantKey!).Any(other => other != row.MerchantKey && known.Contains(other)))
                && (removed || !known.Contains(row.MerchantKey!)))
            .ToList();
        var now = timeProvider.GetUtcNow();
        // A family's names are shared by both directions, so both are evaluated.
        dbContext.CategorisationWorkItems.AddRange(
            from row in joining
            from direction in Enum.GetValues<TransactionDirection>()
            select CategorisationWorkItem.ForKeys(
                ownerUserId, direction, row.DescriptionKey!, row.MerchantKey, now));
        return joining.Count > 0;
    }

    /// <summary>With a model, rows left without a category are scored by a later stage 3 run.</summary>
    public async Task RequestScoringAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        if (await dbContext.CategorisationModels.AnyAsync(model => model.OwnerUserId == ownerUserId, cancellationToken))
        {
            await dbContext.CategorisationStates
                .Where(state => state.OwnerUserId == ownerUserId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(state => state.ScoringPending, true),
                    cancellationToken);
        }
    }

    public void AddAccount(string ownerUserId, Guid accountId) =>
        dbContext.CategorisationWorkItems.Add(
            CategorisationWorkItem.ForAccount(ownerUserId, accountId, timeProvider.GetUtcNow()));

    public void AddAll(string ownerUserId) =>
        dbContext.CategorisationWorkItems.Add(CategorisationWorkItem.ForAll(ownerUserId, timeProvider.GetUtcNow()));

    /// <summary>
    /// Records a learning-signal change. A manual allocation action counts once however many
    /// transactions it covers (FR-055); a removal by delete is not a manual action.
    /// </summary>
    public Task RecordSignalChangeAsync(string ownerUserId, bool manualAction, CancellationToken cancellationToken)
    {
        DateTimeOffset? now = timeProvider.GetUtcNow();
        var actions = manualAction ? 1 : 0;
        return dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.SignalsRevision, state => state.SignalsRevision + 1)
                    .SetProperty(state => state.ManualActionsRevision, state => state.ManualActionsRevision + actions)
                    .SetProperty(state => state.LastSignalChangeAtUtc, now)
                    .SetProperty(state => state.Stage3FailedAttempts, 0)
                    .SetProperty(state => state.Stage3RetryNotBeforeUtc, (DateTimeOffset?)null),
                cancellationToken);
    }
}

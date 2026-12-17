using System.Collections.Concurrent;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Infrastructure.Categorisation;

/// <summary>
/// Fills what SQL cannot compute: description and merchant keys, refreshed when the rule version
/// rises (FR-023), and the decision times of allocations made before release (FR-065, research R1).
/// Works in batches and is safe to repeat.
/// </summary>
public sealed class CategorisationBackfill(
    IServiceScopeFactory scopeFactory,
    CategorisationSignal signal,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(30);

    // Users being filled (null), or whose fill failed and may be tried again from the time held.
    private readonly ConcurrentDictionary<string, DateTimeOffset?> _filling = new(StringComparer.Ordinal);

    /// <summary>Whether a pass over every user has finished on this instance.</summary>
    public bool HasRun { get; private set; }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await FillAsync(null, cancellationToken);
        HasRun = true;
    }

    /// <summary>
    /// One user's rows that were written after the pass, such as by an instance still on the
    /// previous code, so that they never hold that user's runs until a restart (FR-063, FR-066).
    /// </summary>
    public async Task FillOwnerAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        var claimed = _filling.TryAdd(ownerUserId, null)
            || (_filling.TryGetValue(ownerUserId, out var retry)
                && retry <= timeProvider.GetUtcNow()
                && _filling.TryUpdate(ownerUserId, null, retry));
        if (!claimed)
        {
            return;
        }

        try
        {
            await FillAsync(ownerUserId, cancellationToken);
            _filling.TryRemove(ownerUserId, out _);
        }
        catch
        {
            _filling[ownerUserId] = timeProvider.GetUtcNow() + RetryAfterFailure;
            throw;
        }
    }

    private async Task FillAsync(string? onlyOwner, CancellationToken cancellationToken)
    {
        var released = new HashSet<string>(StringComparer.Ordinal);
        // Each batch continues after the last Id it keyed, so none is scanned twice (query review F2).
        Guid? after = null;
        while (await FillKeysAsync(released, after, onlyOwner, cancellationToken) is { } last)
        {
            after = last;
        }

        await AdoptUnsourcedAsync(released, onlyOwner, cancellationToken);
        await FillDecisionTimesAsync(released, onlyOwner, cancellationToken);
        foreach (var ownerUserId in released)
        {
            signal.Raise(ownerUserId, "release");
        }
    }

    // Returns the last Id it keyed, in the database's order; null when no row is left.
    private async Task<Guid?> FillKeysAsync(
        HashSet<string> released,
        Guid? after,
        string? onlyOwner,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var work = scope.ServiceProvider.GetRequiredService<CategorisationWork>();
        var version = MerchantRules.Current.Version;
        var pending = dbContext.Transactions.Where(row => row.MerchantRulesVersion < version);
        if (onlyOwner is not null)
        {
            pending = pending.Where(row => dbContext.Accounts.Any(
                account => account.Id == row.AccountId && account.OwnerUserId == onlyOwner));
        }

        if (after is { } last)
        {
            pending = pending.Where(row => row.Id.CompareTo(last) > 0);
        }

        var rows = await pending
            .OrderBy(row => row.Id)
            .Take(CategorisationSettings.BatchSize)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return null;
        }

        var accountIds = rows.Select(row => row.AccountId).Distinct().ToList();
        var owners = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => accountIds.Contains(account.Id) && account.OwnerUserId != null)
            .ToDictionaryAsync(account => account.Id, account => account.OwnerUserId!, cancellationToken);
        var changedRules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (owners.TryGetValue(row.AccountId, out var owner))
            {
                (row.MerchantRulesVersion == 0 ? released : changedRules).Add(owner);
            }

            row.SetKeys(DescriptionKey.For(row.Description), MerchantKey.For(row.Description), version);
        }

        // Newly keyed rows, and after a rule change the automatic categorisations, are evaluated
        // again. The work is added with the keys, so an interruption loses neither; at release the
        // migration has already added it.
        var keyed = owners.Values.ToHashSet(StringComparer.Ordinal);
        var waiting = await dbContext.CategorisationWorkItems
            .Where(item => item.Kind == CategorisationWorkKind.All && item.ResumeAfterId == null
                && keyed.Contains(item.OwnerUserId)
                && !dbContext.CategorisationStates.Any(state => state.OwnerUserId == item.OwnerUserId
                    && state.RunId != null
                    && state.RunWorkItemId >= item.Id))
            .Select(item => item.OwnerUserId)
            .ToListAsync(cancellationToken);
        var added = keyed.Except(waiting, StringComparer.Ordinal).ToList();
        foreach (var owner in added)
        {
            // Its own context, so creating a state row never saves the batch being built.
            await using var stateScope = scopeFactory.CreateAsyncScope();
            await stateScope.ServiceProvider.GetRequiredService<CategorisationWork>()
                .EnsureStateAsync(owner, cancellationToken);
            work.AddAll(owner);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY LOW", cancellationToken);
            await dbContext.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        dbContext.ChangeTracker.AcceptAllChanges();
        if (changedRules.Count > 0)
        {
            // A stored model was built with the old rules; stage 3 replaces it.
            await dbContext.CategorisationStates
                .Where(state => changedRules.Contains(state.OwnerUserId))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(state => state.ScoringPending, true),
                    cancellationToken);
        }

        foreach (var owner in added.Where(changedRules.Contains))
        {
            signal.Raise(owner, "rules");
        }

        return rows[^1].Id;
    }

    // An instance still on the previous code records an allocation with no source, which nothing in
    // this code does. It is the user's own decision, so it is kept as one (FR-002) and then dated.
    private async Task AdoptUnsourcedAsync(
        HashSet<string> released,
        string? onlyOwner,
        CancellationToken cancellationToken)
    {
        List<string> owners;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            owners = await Unsourced(dbContext)
                .Join(dbContext.Accounts, row => row.AccountId, account => account.Id, (_, account) => account.OwnerUserId!)
                .Where(owner => owner != null && (onlyOwner == null || owner == onlyOwner))
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        foreach (var owner in owners)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var work = scope.ServiceProvider.GetRequiredService<CategorisationWork>();
            await work.EnsureStateAsync(owner, cancellationToken);
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                await dbContext.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY LOW", cancellationToken);
                var adopted = await Unsourced(dbContext)
                    .Where(row => dbContext.Accounts.Any(
                        account => account.Id == row.AccountId && account.OwnerUserId == owner))
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(row => row.AllocationSource, (AllocationSource?)AllocationSource.Manual)
                            .SetProperty(row => row.AllocationDecidedAtUtc, (DateTimeOffset?)null)
                            .SetProperty(row => row.AllocationVersion, row => row.AllocationVersion + 1),
                        cancellationToken);
                if (adopted > 0)
                {
                    work.AddAll(owner);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await work.RecordSignalChangeAsync(owner, manualAction: false, cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });
            released.Add(owner);
        }
    }

    private static IQueryable<Transaction> Unsourced(AppDbContext dbContext) =>
        dbContext.Transactions.Where(row => row.CategoryNodeId != null && row.AllocationSource == null);

    private async Task FillDecisionTimesAsync(
        HashSet<string> released,
        string? onlyOwner,
        CancellationToken cancellationToken)
    {
        List<string> owners;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            owners = await Undated(dbContext)
                .Join(dbContext.Accounts, row => row.AccountId, account => account.Id, (_, account) => account.OwnerUserId!)
                .Where(owner => onlyOwner == null || owner == onlyOwner)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        foreach (var owner in owners)
        {
            await FillOwnerTimesAsync(owner, cancellationToken);
            released.Add(owner);
        }
    }

    private async Task FillOwnerTimesAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var releasedAt = await dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId)
            .Select(state => state.LastSignalChangeAtUtc)
            .SingleOrDefaultAsync(cancellationToken) ?? timeProvider.GetUtcNow();
        var decisions = await LatestDecisionsAsync(dbContext, ownerUserId, cancellationToken);
        while (true)
        {
            dbContext.ChangeTracker.Clear();
            var rows = await Undated(dbContext)
                .Where(row => dbContext.Accounts.Any(
                    account => account.Id == row.AccountId && account.OwnerUserId == ownerUserId))
                .OrderBy(row => row.Id)
                .Take(CategorisationSettings.BatchSize)
                .ToListAsync(cancellationToken);
            if (rows.Count == 0)
            {
                return;
            }

            foreach (var row in rows)
            {
                var prefix = CategorisationAuditWriter.MovedFromPrefix(row.Description, row.TransactionDate, row.Amount);
                row.BackfillDecisionTime(decisions.TryGetValue(prefix, out var decided) ? decided : releasedAt);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    // The latest audit time for each text a manual allocation could have started with. The text is
    // matched against the transaction's own fields, never parsed for them.
    private static async Task<Dictionary<string, DateTimeOffset>> LatestDecisionsAsync(
        AppDbContext dbContext,
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        const string Marker = " was moved from ";
        var latest = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        var audits = dbContext.Audits
            .AsNoTracking()
            .Where(audit => audit.ActingUserId == ownerUserId && audit.EventCode == "TransactionAllocate")
            .Select(audit => new { audit.Description, audit.OccurredAtUtc })
            .AsAsyncEnumerable();
        await foreach (var audit in audits.WithCancellation(cancellationToken))
        {
            for (var index = audit.Description.IndexOf(Marker, StringComparison.Ordinal);
                 index >= 0;
                 index = audit.Description.IndexOf(Marker, index + 1, StringComparison.Ordinal))
            {
                var prefix = audit.Description[..(index + Marker.Length)];
                if (!latest.TryGetValue(prefix, out var known) || audit.OccurredAtUtc > known)
                {
                    latest[prefix] = audit.OccurredAtUtc;
                }
            }
        }

        return latest;
    }

    private static IQueryable<Transaction> Undated(AppDbContext dbContext) =>
        dbContext.Transactions.Where(
            row => row.AllocationSource == AllocationSource.Manual && row.AllocationDecidedAtUtc == null);
}

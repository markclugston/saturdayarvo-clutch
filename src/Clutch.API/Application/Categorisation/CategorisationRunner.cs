using System.Text.Json;
using System.Collections.Concurrent;
using System.Data.SqlTypes;
using System.Diagnostics;
using Clutch.API.Application.Budget;
using Clutch.API.Application.Categories;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Categorisation;

/// <summary>What one run did. A null result from <see cref="CategorisationRunner.RunAsync"/> is no run.</summary>
/// <param name="Outcome">succeeded, failed or stopped.</param>
/// <param name="RetryAfter">How long until a failed run's work may be retried.</param>
public sealed record RunResult(string Outcome, bool WasOverdue, TimeSpan? RetryAfter);

/// <summary>
/// One run of the pipeline for one user: takes the user's lease, then applies all-or-none batches,
/// newest transactions first (research R2, R4). Everything it needs is read from stored state.
/// </summary>
public sealed class CategorisationRunner(
    IServiceScopeFactory scopeFactory,
    ICategoryClassifier classifier,
    CategorisationBackfill backfill,
    BudgetEventsHub events,
    TimeProvider timeProvider,
    ILogger<CategorisationRunner> logger)
{
    private const string Succeeded = "succeeded";
    private const string FailedOutcome = "failed";
    private const string Stopped = "stopped";

    // Background work shares these, so interactive requests keep the database and thread pool (FR-060).
    private readonly SemaphoreSlim _backgroundSlots = new(CategorisationSettings.MaximumConcurrentBackgroundRuns);
    private readonly SemaphoreSlim _trainingSlot = new(1);
    // One full relearn at a time in this instance (075 FR-048).
    private readonly SemaphoreSlim _relearnSlot = new(1);

    // The latest run of each user on this instance, told to check its lease when another takes it.
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _leaseChecks = new(StringComparer.Ordinal);

    /// <summary>Lets a test hold a batch's database transaction open before it commits.</summary>
    public Func<CancellationToken, Task>? BeforeBatchCommit { get; set; }

    /// <summary>Lets a test renew a training run's lease sooner, or make a renewal fail.</summary>
    public TimeSpan LeaseRenewalInterval { get; set; } = CategorisationSettings.LeaseRenewalInterval;

    public Action? BeforeLeaseRenewal { get; set; }

    /// <param name="ownerUserId">Whose transactions to evaluate.</param>
    /// <param name="trigger">A run trigger value of contracts/metrics.md.</param>
    /// <param name="fromSignal">A write path's own wake-up replaces a live run (FR-054).</param>
    public async Task<RunResult?> RunAsync(
        string ownerUserId,
        string trigger,
        bool fromSignal,
        CancellationToken cancellationToken)
    {
        var run = await StartAsync(ownerUserId, trigger, fromSignal, cancellationToken);
        if (run is null)
        {
            return null;
        }

        var started = Stopwatch.GetTimestamp();
        var outcome = Succeeded;
        TimeSpan? retryAfter = null;
        CategorisationMetrics.RunStarted(run.Trigger);
        try
        {
            await WorkAsync(run, cancellationToken);
        }
        catch (RunReplacedException)
        {
            outcome = Stopped;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = Stopped;
        }
        catch (Exception exception)
        {
            outcome = FailedOutcome;
            CategorisationMetrics.RunFailed(run.Trigger);
            logger.LogError(
                new RedactedException(exception),
                "Categorisation run {RunId} for user {UserId} failed.",
                run.RunId,
                run.OwnerUserId);
            retryAfter = run.IsRelearn
                ? await FailRelearnAsync(run)
                : await RecordFailureAsync(run, CancellationToken.None);
        }
        finally
        {
            CategorisationMetrics.RunFinished(
                run.Trigger, FurthestStage(run.Furthest), outcome, Stopwatch.GetElapsedTime(started));
            _leaseChecks.TryRemove(KeyValuePair.Create(run.OwnerUserId, run.LeaseCheck));
            await ReleaseAsync(run);
            if (run.IsRelearn)
            {
                FreeRelearnSlots();
            }
        }

        return new RunResult(outcome, run.IsOverdue, retryAfter);
    }

    // Oldest first, so one user pressing again and again cannot keep the others waiting (FR-048).
    // A relearn held up by its own user's overdue run does not hold up the queue.
    private static Task<bool> HasOlderWaitingRelearnAsync(
        AppDbContext dbContext,
        CategorisationRelearn relearn,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var requested = relearn.RequestedAtUtc;
        var ownerUserId = relearn.OwnerUserId;
        return dbContext.CategorisationRelearns.AnyAsync(
            other => other.State == RelearnState.Waiting
                && other.RequestedAtUtc < requested
                && other.OwnerUserId != ownerUserId
                && dbContext.CategorisationStates.Any(state => state.OwnerUserId == other.OwnerUserId
                    && (state.RunId == null
                        || state.RunLeaseExpiresAtUtc < now
                        || (!state.RunIsOverdue && !state.RunIsRelearn))),
            cancellationToken);
    }

    /// <summary>Whether a waiting relearn could start now: its own slot and a background slot are free.</summary>
    public bool RelearnSlotsFree => _relearnSlot.CurrentCount > 0 && _backgroundSlots.CurrentCount > 0;

    // Never waits: a relearn is background work (074 FR-060), and one that cannot start stays Waiting.
    private async Task<bool> TryTakeRelearnSlotsAsync(CancellationToken cancellationToken)
    {
        if (!await _relearnSlot.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return false;
        }

        if (await _backgroundSlots.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return true;
        }

        _relearnSlot.Release();
        return false;
    }

    private void FreeRelearnSlots()
    {
        _backgroundSlots.Release();
        _relearnSlot.Release();
    }

    // Decides whether there is anything to do and takes the lease; null is no run.
    private async Task<Run?> StartAsync(
        string ownerUserId,
        string trigger,
        bool fromSignal,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var state = await dbContext.CategorisationStates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.OwnerUserId == ownerUserId, cancellationToken);
        if (state is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var items = await dbContext.CategorisationWorkItems
            .AsNoTracking()
            .Where(item => item.OwnerUserId == ownerUserId
                && (item.RetryNotBeforeUtc == null || item.RetryNotBeforeUtc <= now))
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var mlActive = state.ManualActionsRevision - state.MlManualActionsRevision
                >= CategorisationSettings.OverdueManualActions
            && (await EligibilityAsync(dbContext, ownerUserId, cancellationToken)).IsActive;
        var stage3 = Stage3Schedule.Evaluate(state, now, mlActive);
        var includeStage3 = stage3 is Stage3Status.Due or Stage3Status.Overdue;
        var overdue = stage3 == Stage3Status.Overdue;
        var free = state.RunId is null || state.RunLeaseExpiresAtUtc < now;

        // A waiting relearn is newer work than a run that is not overdue; an overdue ML run it waits for (FR-048).
        var relearn = await dbContext.CategorisationRelearns
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.OwnerUserId == ownerUserId, cancellationToken);
        // With no slot free it stays Waiting and takes no lease, so the user's other work goes on.
        var relearnDue = relearn is { State: RelearnState.Waiting }
            && (free || (!state.RunIsOverdue && !state.RunIsRelearn))
            && RelearnSlotsFree
            && !await HasOlderWaitingRelearnAsync(dbContext, relearn, now, cancellationToken);
        if (!relearnDue && state.RunIsRelearn && !free)
        {
            // Other work waits behind a relearn that holds the lease (FR-048).
            return null;
        }

        if (items.Count == 0 && !includeStage3 && !relearnDue)
        {
            if (free && (state.ViewChangesPending || state.RunId is not null))
            {
                // Left behind by a run that ended without finishing.
                await ClearAbandonedAsync(dbContext, ownerUserId, now, cancellationToken);
            }

            return null;
        }

        // The release backfill gives every row keys and decision times before its user runs (FR-065).
        var rulesVersion = MerchantRules.Current.Version;
        var held = await (
            from transaction in dbContext.Transactions
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
                && (transaction.MerchantRulesVersion < rulesVersion
                    || (transaction.CategoryNodeId != null && transaction.AllocationSource == null)
                    || (transaction.AllocationSource == AllocationSource.Manual
                        && transaction.AllocationDecidedAtUtc == null))
            select transaction.Id)
            .AnyAsync(cancellationToken);
        if (held)
        {
            // Until the start-up pass ends it fills them; after it, only this can.
            if (backfill.HasRun && await _backgroundSlots.WaitAsync(TimeSpan.Zero, cancellationToken))
            {
                try
                {
                    await backfill.FillOwnerAsync(ownerUserId, cancellationToken);
                }
                finally
                {
                    _backgroundSlots.Release();
                }
            }

            return null;
        }

        if (relearnDue)
        {
            if (!await TryTakeRelearnSlotsAsync(cancellationToken))
            {
                return null;
            }

            Run? started = null;
            try
            {
                started = await StartRelearnAsync(dbContext, state, relearn!, now, cancellationToken);
                return started;
            }
            finally
            {
                // A run that started keeps them until it ends.
                if (started is null)
                {
                    FreeRelearnSlots();
                }
            }
        }

        // Only the path above makes a relearn run, whatever asked for this one.
        if (trigger == "relearn")
        {
            trigger = "resume";
        }

        var runId = Guid.NewGuid();
        long? maxItemId = items.Count == 0 ? 0 : items[^1].Id;
        var replaces = fromSignal || overdue;
        DateTimeOffset? expiry = now + CategorisationSettings.LeaseLifetime;
        var taken = await dbContext.CategorisationStates
            .Where(item => item.OwnerUserId == ownerUserId
                && (item.RunId == null
                    || item.RunLeaseExpiresAtUtc < now
                    || (!item.RunIsOverdue
                        && !item.RunIsRelearn
                        && (replaces
                            || item.RunWorkItemId < maxItemId
                            || (includeStage3 && !item.RunIncludesStage3)))))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.RunId, (Guid?)runId)
                    .SetProperty(item => item.RunIsOverdue, overdue)
                    .SetProperty(item => item.RunIncludesStage3, includeStage3)
                    .SetProperty(item => item.RunIsRelearn, false)
                    .SetProperty(item => item.RunWorkItemId, maxItemId)
                    .SetProperty(item => item.RunLeaseExpiresAtUtc, expiry),
                cancellationToken);
        if (taken == 0)
        {
            return null;
        }

        // Read again under the lease: these revisions are the state this run takes (FR-056).
        var taking = await dbContext.CategorisationStates
            .AsNoTracking()
            .SingleAsync(item => item.OwnerUserId == ownerUserId, cancellationToken);
        var runTrigger = overdue ? "overdue_ml"
            : items.Any(item => item.FailedAttempts > 0) || (includeStage3 && state.Stage3FailedAttempts > 0) ? "retry"
            : includeStage3 && items.Count == 0 ? "ml"
            : trigger;
        var run = new Run(ownerUserId, runId, runTrigger, taking, items, includeStage3, overdue);
        _leaseChecks.AddOrUpdate(
            ownerUserId,
            run.LeaseCheck,
            (_, replaced) =>
            {
                replaced.Release();
                return run.LeaseCheck;
            });
        return run;
    }

    // Takes the lease for a waiting relearn and starts it, or gives the lease back when it was cancelled first.
    private async Task<Run?> StartRelearnAsync(
        AppDbContext dbContext,
        CategorisationState state,
        CategorisationRelearn relearn,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ownerUserId = state.OwnerUserId;
        var runId = relearn.RelearnId;
        DateTimeOffset? expiry = now + CategorisationSettings.LeaseLifetime;
        var taken = await dbContext.CategorisationStates
            .Where(item => item.OwnerUserId == ownerUserId
                && (item.RunId == null
                    || item.RunLeaseExpiresAtUtc < now
                    || (!item.RunIsOverdue && !item.RunIsRelearn)))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.RunId, (Guid?)runId)
                    .SetProperty(item => item.RunIsOverdue, false)
                    .SetProperty(item => item.RunIncludesStage3, false)
                    .SetProperty(item => item.RunIsRelearn, true)
                    .SetProperty(item => item.RunWorkItemId, (long?)null)
                    .SetProperty(item => item.RunLeaseExpiresAtUtc, expiry),
                cancellationToken);
        if (taken == 0)
        {
            return null;
        }

        DateTimeOffset? beat = now;
        var begun = false;
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            begun = await dbContext.CategorisationRelearns
                .Where(item => item.OwnerUserId == ownerUserId
                    && item.RelearnId == runId
                    && item.State == RelearnState.Waiting)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.State, RelearnState.Running)
                        .SetProperty(item => item.StartedAtUtc, beat)
                        .SetProperty(item => item.HeartbeatAtUtc, beat),
                    cancellationToken) > 0;
            if (begun)
            {
                await BumpRelearnRevisionAsync(dbContext, ownerUserId, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });
        var taking = await dbContext.CategorisationStates
            .AsNoTracking()
            .SingleAsync(item => item.OwnerUserId == ownerUserId, cancellationToken);
        var run = new Run(ownerUserId, runId, "relearn", taking, [], includesStage3: false, isOverdue: false);
        if (!begun)
        {
            // Cancelled while it waited: nothing to run.
            await ReleaseAsync(run);
            return null;
        }

        _leaseChecks.AddOrUpdate(
            ownerUserId,
            run.LeaseCheck,
            (_, replaced) =>
            {
                replaced.Release();
                return run.LeaseCheck;
            });
        await PublishRelearnAsync(dbContext, ownerUserId, cancellationToken);
        logger.LogInformation("Full relearn {RelearnId} for user {UserId} started.", runId, ownerUserId);
        return run;
    }

    private static Task BumpRelearnRevisionAsync(
        AppDbContext dbContext,
        string ownerUserId,
        CancellationToken cancellationToken) =>
        dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(state => state.RelearnRevision, state => state.RelearnRevision + 1),
                cancellationToken);

    private async Task PublishRelearnAsync(AppDbContext dbContext, string ownerUserId, CancellationToken cancellationToken)
    {
        var revision = await dbContext.CategorisationStates
            .AsNoTracking()
            .Where(state => state.OwnerUserId == ownerUserId)
            .Select(state => state.RelearnRevision)
            .SingleAsync(cancellationToken);
        events.PublishRelearn(ownerUserId, revision);
    }

    private async Task WorkAsync(Run run, CancellationToken cancellationToken)
    {
        if (run.IsRelearn)
        {
            await RelearnAsync(run, cancellationToken);
            return;
        }

        await SkipExhaustedAsync(run, cancellationToken);
        var keys = run.Items.Where(item => item.Kind == CategorisationWorkKind.Keys).ToList();
        if (keys.Count > 0)
        {
            run.Current = keys;
            await ProcessKeysAsync(run, keys, cancellationToken);
            run.Current = [];
            if (run.NeedsScoring && !run.IncludesStage3)
            {
                await MarkScoringPendingAsync(run, cancellationToken);
            }
        }

        await BumpViewAsync(run, cancellationToken);
        var bulk = run.Items.Where(item => item.Kind != CategorisationWorkKind.Keys).ToList();
        if (!run.IncludesStage3 && bulk.Count == 0)
        {
            return;
        }

        // A run's Keys items never wait for a slot; the rest stays recorded for the poll.
        if (!await _backgroundSlots.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            await MarkScoringPendingAsync(run, cancellationToken);
            return;
        }

        try
        {
            if (run.IncludesStage3)
            {
                run.InStage3 = true;
                await RunStage3Async(run, cancellationToken);
                run.InStage3 = false;
                await BumpViewAsync(run, cancellationToken);
            }

            foreach (var item in bulk)
            {
                run.Current = [item];
                await ProcessBulkAsync(run, item, cancellationToken);
                run.Current = [];
            }

            if (!run.IncludesStage3 && bulk.Count > 0)
            {
                await MarkScoringPendingAsync(run, cancellationToken);
            }

            await BumpViewAsync(run, cancellationToken);
        }
        finally
        {
            _backgroundSlots.Release();
        }
    }

    // Keys items: every non-manual transaction sharing a description or merchant family (FR-043).
    private async Task ProcessKeysAsync(
        Run run,
        IReadOnlyList<CategorisationWorkItem> items,
        CancellationToken cancellationToken)
    {
        var outDescriptions = Keys(items, TransactionDirection.Outgoing, item => item.DescriptionKey);
        var outMerchants = Keys(items, TransactionDirection.Outgoing, item => item.MerchantKey);
        var inDescriptions = Keys(items, TransactionDirection.Incoming, item => item.DescriptionKey);
        var inMerchants = Keys(items, TransactionDirection.Incoming, item => item.MerchantKey);
        var ids = items.Select(item => item.Id).ToList();
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            outMerchants = await EvidenceReader.AffectedMerchantKeysAsync(
                dbContext, run.OwnerUserId, outMerchants, cancellationToken);
            inMerchants = await EvidenceReader.AffectedMerchantKeysAsync(
                dbContext, run.OwnerUserId, inMerchants, cancellationToken);
        }

        (DateOnly Date, Guid Id)? after = null;
        while (true)
        {
            // One filter per key index, so each seeks (query review F1).
            var batch = await ReadRowsAsync(
                run,
                [
                    query => query.Where(row =>
                        (row.Direction == TransactionDirection.Outgoing && outDescriptions.Contains(row.DescriptionKey!))
                        || (row.Direction == TransactionDirection.Incoming && inDescriptions.Contains(row.DescriptionKey!))),
                    query => query.Where(row => row.DescriptionKey != null && (
                        (row.Direction == TransactionDirection.Outgoing && outMerchants.Contains(row.MerchantKey!))
                        || (row.Direction == TransactionDirection.Incoming && inMerchants.Contains(row.MerchantKey!)))),
                ],
                after,
                cancellationToken);
            var rows = batch.Rows;
            var last = !batch.Full;
            var changes = await EvaluateAsync(run, rows, mlInactive: false, cancellationToken);
            await CommitAsync(
                run,
                changes,
                async dbContext =>
                {
                    if (last)
                    {
                        await dbContext.CategorisationWorkItems
                            .Where(item => ids.Contains(item.Id))
                            .ExecuteDeleteAsync(cancellationToken);
                    }
                },
                cancellationToken);
            if (last)
            {
                return;
            }

            after = batch.Cursor;
        }
    }

    // Account and All items continue after their stored resume point (FR-062, FR-063).
    private async Task ProcessBulkAsync(Run run, CategorisationWorkItem item, CancellationToken cancellationToken)
    {
        (DateOnly Date, Guid Id)? after = item.ResumeAfterDate is { } date && item.ResumeAfterId is { } id
            ? (date, id)
            : null;
        while (true)
        {
            var batch = await ReadRowsAsync(run, query => Scope(query, item), after, cancellationToken, AccountOf(item));
            var rows = batch.Rows;
            var last = !batch.Full;
            var changes = await EvaluateAsync(run, rows, mlInactive: false, cancellationToken);
            await CommitAsync(
                run,
                changes,
                dbContext => AdvanceAsync(dbContext, item.Id, batch.Cursor, last, cancellationToken),
                cancellationToken);
            if (last)
            {
                return;
            }

            after = batch.Cursor;
        }
    }

    private static Guid? AccountOf(CategorisationWorkItem item) =>
        item.Kind == CategorisationWorkKind.Account ? item.AccountId : null;

    private static IQueryable<Transaction> Scope(IQueryable<Transaction> query, CategorisationWorkItem item) =>
        item.Kind == CategorisationWorkKind.Account ? query.Where(row => row.AccountId == item.AccountId) : query;

    private static async Task AdvanceAsync(
        AppDbContext dbContext,
        long itemId,
        (DateOnly Date, Guid Id)? cursor,
        bool last,
        CancellationToken cancellationToken)
    {
        var items = dbContext.CategorisationWorkItems.Where(item => item.Id == itemId);
        if (last || cursor is null)
        {
            await items.ExecuteDeleteAsync(cancellationToken);
            return;
        }

        DateOnly? date = cursor.Value.Date;
        Guid? id = cursor.Value.Id;
        await items.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(item => item.ResumeAfterDate, date)
                .SetProperty(item => item.ResumeAfterId, id)
                .SetProperty(item => item.FailedAttempts, 0)
                .SetProperty(item => item.RetryNotBeforeUtc, (DateTimeOffset?)null),
            cancellationToken);
    }

    private Task<Batch> ReadRowsAsync(
        Run run,
        Func<IQueryable<Transaction>, IQueryable<Transaction>> filter,
        (DateOnly Date, Guid Id)? after,
        CancellationToken cancellationToken,
        Guid? accountId = null) =>
        ReadRowsAsync(run, [query => filter(query.Where(row => row.DescriptionKey != null))], after, cancellationToken, accountId);

    // The next batch of the owner's non-manual transactions, newest first. Its ids are picked by one
    // query per owner account and filter, each a seek on IX_Transactions_Batch or a key index, then
    // merged here in the database's order, so cost follows the owner's rows, not every user's
    // (independent query review F1). Whether the batch is full, and where the next one starts, come
    // from the ids, so a row deleted before the fetch never ends the walk early (review V1).
    private async Task<Batch> ReadRowsAsync(
        Run run,
        IReadOnlyList<Func<IQueryable<Transaction>, IQueryable<Transaction>>> filters,
        (DateOnly Date, Guid Id)? after,
        CancellationToken cancellationToken,
        Guid? onlyAccountId = null)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = run.OwnerUserId;
        // An Account item reads only its account, still checked against the owner (review V2).
        var accountIds = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.OwnerUserId == ownerUserId
                && (onlyAccountId == null || account.Id == onlyAccountId))
            .Select(account => account.Id)
            .ToListAsync(cancellationToken);
        var keys = new List<BatchKey>();
        foreach (var accountId in accountIds)
        {
            foreach (var filter in filters)
            {
                // Each filter requires a description key itself, so a Keys filter can seek on its own
                // key index rather than the whole account's keyed range (review V3).
                var candidates = filter(dbContext.Transactions.AsNoTracking().Where(row => row.AccountId == accountId
                    && (row.AllocationSource == AllocationSource.Automatic
                        || (row.AllocationSource == null && row.CategoryNodeId == null))));
                keys.AddRange(await After(candidates, after)
                    .OrderByDescending(row => row.TransactionDate)
                    .ThenByDescending(row => row.Id)
                    .Take(CategorisationSettings.BatchSize)
                    .Select(row => new BatchKey { Date = row.TransactionDate, Id = row.Id })
                    .ToListAsync(cancellationToken));
            }
        }

        // SQL Server orders uniqueidentifier differently from .NET's Guid.
        var picked = keys
            .DistinctBy(key => key.Id)
            .OrderByDescending(key => key.Date)
            .ThenByDescending(key => new SqlGuid(key.Id))
            .Take(CategorisationSettings.BatchSize)
            .ToList();
        if (picked.Count == 0)
        {
            return new Batch([], Full: false, Cursor: null);
        }

        var ids = picked.Select(key => key.Id).ToList();
        var rows = await dbContext.Transactions
            .AsNoTracking()
            .Where(row => ids.Contains(row.Id))
            .Select(row => new Row(
                row.Id,
                row.TransactionDate,
                row.Description,
                row.Amount,
                row.Direction,
                row.AccountId,
                row.DescriptionKey!,
                row.MerchantKey,
                row.CategoryNodeId,
                row.AllocationSource,
                row.AutomaticStage,
                row.AllocationVersion,
                row.AutomaticConfidence))
            .ToListAsync(cancellationToken);
        var position = ids.Select((id, index) => (id, index)).ToDictionary(item => item.id, item => item.index);
        return new Batch(
            [.. rows.OrderBy(row => position[row.Id])],
            Full: picked.Count == CategorisationSettings.BatchSize,
            Cursor: (picked[^1].Date, picked[^1].Id));
    }

    private static IQueryable<Transaction> After(IQueryable<Transaction> query, (DateOnly Date, Guid Id)? after)
    {
        if (after is not { } cursor)
        {
            return query;
        }

        var date = cursor.Date;
        var id = cursor.Id;
        return query.Where(row => row.TransactionDate < date
            || (row.TransactionDate == date && row.Id.CompareTo(id) < 0));
    }

    private sealed class BatchKey
    {
        public DateOnly Date { get; init; }

        public Guid Id { get; init; }
    }

    // One batch: its rows, whether more may follow, and where the next batch starts.
    private sealed record Batch(List<Row> Rows, bool Full, (DateOnly Date, Guid Id)? Cursor);

    // Stages 1 and 2 over a batch. An ML categorisation with no evidence keeps its category until
    // stage 3 (FR-039), unless ML is inactive.
    private async Task<List<Change>> EvaluateAsync(
        Run run,
        IReadOnlyList<Row> rows,
        bool mlInactive,
        CancellationToken cancellationToken)
    {
        var changes = new List<Change>();
        foreach (var (row, decision, _) in await DecideAsync(run, rows, withMatch: false, cancellationToken))
        {
            if (Deterministic(row, decision) is { } change)
            {
                changes.Add(change);
            }
            else if (decision.PassesOn)
            {
                // A row a certain key no longer covers goes back to Unallocated and is scored by step 3.
                if (row.Source == AllocationSource.Automatic && (row.Stage != AutomaticStage.Ml || mlInactive))
                {
                    changes.Add(Unallocate(
                        row,
                        row.Stage == AutomaticStage.Ml ? "ML inactive"
                        : decision.NotCertain is not null ? "not certain"
                        : "no evidence"));
                }

                if (row.Source != AllocationSource.Automatic || row.Stage != AutomaticStage.Ml)
                {
                    run.NeedsScoring = true;
                }

                if (mlInactive || (decision.NotCertain is not null && await HasNoModelToWaitForAsync(run, cancellationToken)))
                {
                    RecordNotCertain(decision);
                }
            }
        }

        return changes;
    }

    // No stored model, and none coming: ML is inactive, or these signals already failed to make one.
    // What stages 1 and 2 leave then stays Unallocated. Read once per run.
    private async Task<bool> HasNoModelToWaitForAsync(Run run, CancellationToken cancellationToken)
    {
        if (run.NoModelToWaitFor is { } known)
        {
            return known;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = run.OwnerUserId;
        var none = !await dbContext.CategorisationModels.AnyAsync(model => model.OwnerUserId == ownerUserId, cancellationToken)
            && (run.State.SignalsRevision == run.State.MlSignalsRevision
                || !(await EligibilityAsync(dbContext, ownerUserId, cancellationToken)).IsActive);
        run.NoModelToWaitFor = none;
        return none;
    }

    private async Task<Evidence> ReadEvidenceAsync(Run run, IReadOnlyList<Row> rows, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Read once per run: they change only by a manual action, whose work starts a newer run
        // (query review F3).
        run.DecidedMerchantKeys ??= await EvidenceReader.DecidedMerchantKeysAsync(
            dbContext, run.OwnerUserId, cancellationToken);
        return await EvidenceReader.ReadAsync(
            dbContext,
            run.OwnerUserId,
            [.. rows.Select(row => row.DescriptionKey).Distinct(StringComparer.Ordinal)],
            [.. rows.Select(row => row.MerchantKey).OfType<string>().Distinct(StringComparer.Ordinal)],
            run.DecidedMerchantKeys,
            run.MerchantKeys ??= await EvidenceReader.MerchantKeysAsync(dbContext, run.OwnerUserId, cancellationToken),
            cancellationToken);
    }

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private async Task<List<(Row Row, PipelineDecision Decision, IReadOnlyList<LearningSignal> Match)>> DecideAsync(
        Run run,
        IReadOnlyList<Row> rows,
        bool withMatch,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var evidence = run.RelearnEvidence ?? await ReadEvidenceAsync(run, rows, cancellationToken);
        var today = Today();
        return [.. rows.Select(row =>
        {
            var decision = evidence.Decide(row.Direction, row.DescriptionKey, row.MerchantKey, today);
            run.Reached(decision.StageReached);
            IReadOnlyList<LearningSignal> match = withMatch && decision.PassesOn
                ? evidence.Match(row.Direction, row.DescriptionKey, row.MerchantKey)
                : [];
            return (row, decision, match);
        })];
    }

    // The change a certain key makes; null when there is none (FR-001, FR-002).
    private static Change? Deterministic(Row row, PipelineDecision decision)
    {
        if (decision is not { CategoryId: { } category, Stage: { } stage, Evidence: { } evidence })
        {
            return null;
        }

        var confidence = decision.Confidence ?? 1m;
        return row.CategoryId == category && row.Source == AllocationSource.Automatic && row.Stage == stage
            && row.Confidence == confidence
            ? null
            : new Change(
                row,
                category,
                stage,
                CategorisationAuditWriter.StageName(stage),
                stage == AutomaticStage.Exact
                    ? CategorisationAuditWriter.ExactEvidence(evidence)
                    : CategorisationAuditWriter.MerchantEvidence(evidence, decision.Merchant),
                confidence);
    }

    // A transaction whose key was not certain ends Unallocated because step 3 did not allocate it.
    private static void RecordNotCertain(PipelineDecision decision)
    {
        if (decision.NotCertain is { } key)
        {
            CategorisationMetrics.Abstention(
                key == NotCertainKey.Description ? "not_certain_description" : "not_certain_merchant");
        }
    }

    private static Change Unallocate(Row row, string reason) =>
        new(row, null, row.Stage ?? AutomaticStage.Ml, "re-evaluation", reason);

    // Applies one batch in one database transaction: conditional updates, their audit rows, the work
    // item's progress and the lease, or none of them (FR-050, FR-053, FR-062).
    private async Task CommitAsync(
        Run run,
        IReadOnlyList<Change> changes,
        Func<AppDbContext, Task> progress,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categories = scope.ServiceProvider.GetRequiredService<CategoryNodeService>();
        var paths = changes.Count == 0
            ? []
            : AllocationService.Paths(await categories.GetTreeAsync(run.OwnerUserId, cancellationToken));
        // Never a category that is gone or another user's (FR-051).
        var allowed = changes.Where(change => change.CategoryId is not { } id || paths.ContainsKey(id)).ToList();
        var applied = new List<Change>();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            applied.Clear();
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            // A deadlock with a user's write always rolls back this batch, never theirs.
            await dbContext.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY LOW", cancellationToken);
            var now = timeProvider.GetUtcNow();
            // Rows are locked in the database's Id order, as every write path does (plan.md write order).
            foreach (var group in allowed
                         .Where(change => !change.ConfidenceOnly)
                         .GroupBy(change => (
                             change.CategoryId,
                             change.Stage,
                             Confidence: change.Stage == AutomaticStage.Ml ? null : change.Confidence,
                             change.Row.Version,
                             Previous: change.Row.CategoryId))
                         .OrderBy(group => group.Min(change => new SqlGuid(change.Row.Id))))
            {
                applied.AddRange(await UpdateAsync(dbContext, [.. group], now, cancellationToken));
            }

            // Step 3 confidences differ row by row, so the batch's are written together, after the moves.
            var scored = applied
                .Where(change => change.Stage == AutomaticStage.Ml && change.CategoryId is not null)
                .Select(change => new ConfidenceWrite(change, change.Row.Version + 1, change.Row.Version + 1))
                .Concat(allowed
                    .Where(change => change.ConfidenceOnly)
                    .Select(change => new ConfidenceWrite(change, change.Row.Version, change.Row.Version + 1)))
                .OrderBy(write => new SqlGuid(write.Change.Row.Id))
                .ToList();
            var written = await WriteConfidencesAsync(dbContext, scored, cancellationToken);
            applied.AddRange(scored
                .Select(write => write.Change)
                .Where(change => change.ConfidenceOnly && written.Contains(change.Row.Id)));

            foreach (var change in applied.Where(change => !change.ConfidenceOnly
                && change.Row.CategoryId != change.CategoryId))
            {
                dbContext.Audits.Add(CategorisationAuditWriter.Automatic(
                    run.OwnerUserId,
                    now,
                    change.Row.Description,
                    change.Row.Date,
                    change.Row.Amount,
                    Path(paths, change.Row.CategoryId),
                    Path(paths, change.CategoryId),
                    change.StageText,
                    change.Evidence,
                    change.CategoryId is null ? null : Confidence.Percent(change.Confidence ?? 1m, change.Stage),
                    run.IsRelearn));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await progress(dbContext);
            await RenewAsync(dbContext, run, applied.Count > 0, cancellationToken);
            if (BeforeBatchCommit is { } hook)
            {
                await hook(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });

        foreach (var change in applied.Where(change => change.ConfidenceOnly || change.Row.CategoryId != change.CategoryId))
        {
            CategorisationMetrics.Change(
                change.Stage,
                change.ConfidenceOnly ? "confidence"
                : change.CategoryId is null ? "unallocated"
                : change.Row.CategoryId is null ? "applied"
                : "changed");
        }
    }

    // One statement for the rows that share a destination and a read state; returns those it changed.
    private static async Task<IReadOnlyList<Change>> UpdateAsync(
        AppDbContext dbContext,
        List<Change> group,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var first = group[0];
        var ids = group.Select(change => change.Row.Id).OrderBy(id => new SqlGuid(id)).ToList();
        var category = first.CategoryId;
        var previous = first.Row.CategoryId;
        var version = first.Row.Version;
        var next = version + 1;
        AllocationSource? source = category is null ? null : AllocationSource.Automatic;
        AutomaticStage? stage = category is null ? null : first.Stage;
        DateTimeOffset? decided = now;
        // Step 3's is written afterwards, with the rest of the batch's.
        decimal? confidence = category is null || first.Stage == AutomaticStage.Ml ? null : first.Confidence;
        var updated = await dbContext.Transactions
            .Where(row => ids.Contains(row.Id)
                && row.AllocationVersion == version
                && row.CategoryNodeId == previous
                && (row.AllocationSource == AllocationSource.Automatic
                    || (row.AllocationSource == null && row.CategoryNodeId == null)))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.CategoryNodeId, category)
                    .SetProperty(row => row.AllocationSource, source)
                    .SetProperty(row => row.AutomaticStage, stage)
                    .SetProperty(row => row.AutomaticConfidence, confidence)
                    .SetProperty(row => row.AllocationDecidedAtUtc, decided)
                    .SetProperty(row => row.AllocationVersion, next),
                cancellationToken);
        if (updated == group.Count)
        {
            return group;
        }

        // Some changed since they were read; keep only the rows this statement wrote.
        var written = (await dbContext.Transactions
            .Where(row => ids.Contains(row.Id) && row.AllocationVersion == next && row.AllocationDecidedAtUtc == now)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken)).ToHashSet();
        return [.. group.Where(change => written.Contains(change.Row.Id))];
    }

    // One statement for every new step 3 confidence, each conditional on its row's version (FR-023).
    // Returns the rows it wrote.
    private static async Task<HashSet<Guid>> WriteConfidencesAsync(
        AppDbContext dbContext,
        List<ConfidenceWrite> writes,
        CancellationToken cancellationToken)
    {
        if (writes.Count == 0)
        {
            return [];
        }

        var json = JsonSerializer.Serialize(writes.Select(write => new
        {
            write.Change.Row.Id,
            write.Version,
            write.Next,
            Category = write.Change.CategoryId,
            write.Change.Confidence,
        }));
        var written = await dbContext.Database
            .SqlQuery<Guid>(
                $"""
                UPDATE t SET t.[AutomaticConfidence] = c.[Confidence], t.[AllocationVersion] = c.[Next]
                OUTPUT inserted.[Id] AS [Value]
                FROM [Transactions] AS t
                INNER JOIN OPENJSON({json}) WITH (
                    [Id] uniqueidentifier, [Version] bigint, [Next] bigint,
                    [Category] uniqueidentifier, [Confidence] decimal(5,4)) AS c ON c.[Id] = t.[Id]
                WHERE t.[AllocationVersion] = c.[Version] AND t.[CategoryNodeId] = c.[Category]
                    AND t.[AllocationSource] = 'Automatic' AND t.[AutomaticStage] = 'Ml'
                """)
            .ToListAsync(cancellationToken);
        return [.. written];
    }

    private sealed record ConfidenceWrite(Change Change, long Version, long Next);

    // The batch commits only while the lease is still this run's (research R2).
    private async Task RenewAsync(AppDbContext dbContext, Run run, bool changed, CancellationToken cancellationToken)
    {
        DateTimeOffset? expiry = timeProvider.GetUtcNow() + CategorisationSettings.LeaseLifetime;
        var owned = await Owned(dbContext, run).ExecuteUpdateAsync(
            setters => setters
                .SetProperty(state => state.RunLeaseExpiresAtUtc, expiry)
                .SetProperty(state => state.ViewChangesPending, state => state.ViewChangesPending || changed),
            cancellationToken);
        if (owned == 0)
        {
            throw new RunReplacedException();
        }
    }

    private static IQueryable<CategorisationState> Owned(AppDbContext dbContext, Run run)
    {
        var ownerUserId = run.OwnerUserId;
        Guid? runId = run.RunId;
        return dbContext.CategorisationStates.Where(state => state.OwnerUserId == ownerUserId && state.RunId == runId);
    }

    // Tells the open Budget pages about saved changes (FR-071).
    private async Task BumpViewAsync(Run run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var bumped = await Owned(dbContext, run)
            .Where(state => state.ViewChangesPending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.ViewRevision, state => state.ViewRevision + 1)
                    .SetProperty(state => state.ViewChangesPending, false),
                cancellationToken);
        if (bumped > 0)
        {
            await PublishAsync(dbContext, run.OwnerUserId, cancellationToken);
        }
    }

    private async Task ClearAbandonedAsync(
        AppDbContext dbContext,
        string ownerUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var bumped = await dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId
                && (state.RunId == null || state.RunLeaseExpiresAtUtc < now))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.ViewRevision,
                        state => state.ViewRevision + (state.ViewChangesPending ? 1 : 0))
                    .SetProperty(state => state.ViewChangesPending, false)
                    .SetProperty(state => state.RunId, (Guid?)null)
                    .SetProperty(state => state.RunIsOverdue, false)
                    .SetProperty(state => state.RunIncludesStage3, false)
                    .SetProperty(state => state.RunIsRelearn, false)
                    .SetProperty(state => state.RunWorkItemId, (long?)null)
                    .SetProperty(state => state.RunLeaseExpiresAtUtc, (DateTimeOffset?)null),
                cancellationToken);
        if (bumped > 0)
        {
            await PublishAsync(dbContext, ownerUserId, cancellationToken);
        }
    }

    private async Task PublishAsync(AppDbContext dbContext, string ownerUserId, CancellationToken cancellationToken)
    {
        var revision = await dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId)
            .Select(state => state.ViewRevision)
            .SingleAsync(cancellationToken);
        events.Publish(ownerUserId, revision);
    }

    // With a model, rows left for ML are scored by a later stage 3 run.
    private async Task MarkScoringPendingAsync(Run run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = run.OwnerUserId;
        if (await dbContext.CategorisationModels.AnyAsync(model => model.OwnerUserId == ownerUserId, cancellationToken))
        {
            await Owned(dbContext, run).ExecuteUpdateAsync(
                setters => setters.SetProperty(state => state.ScoringPending, true),
                cancellationToken);
        }
    }

    private async Task ReleaseAsync(Run run)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await Owned(dbContext, run).ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.RunId, (Guid?)null)
                    .SetProperty(state => state.RunIsOverdue, false)
                    .SetProperty(state => state.RunIncludesStage3, false)
                    .SetProperty(state => state.RunIsRelearn, false)
                    .SetProperty(state => state.RunWorkItemId, (long?)null)
                    .SetProperty(state => state.RunLeaseExpiresAtUtc, (DateTimeOffset?)null),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The lease expires by itself.
            logger.LogWarning(
                new RedactedException(exception), "The lease of run {RunId} could not be released.", run.RunId);
        }
    }

    // Counts the failure on the stored work, so every instance honours the delay (FR-064).
    private async Task<TimeSpan?> RecordFailureAsync(Run run, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = timeProvider.GetUtcNow();
            int attempts;
            if (run.InStage3)
            {
                attempts = run.State.Stage3FailedAttempts + 1;
                DateTimeOffset? retry = now + CategorisationSettings.RetryDelay(attempts);
                var ownerUserId = run.OwnerUserId;
                var revision = run.State.SignalsRevision;
                await dbContext.CategorisationStates
                    .Where(state => state.OwnerUserId == ownerUserId && state.SignalsRevision == revision)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(state => state.Stage3FailedAttempts, attempts)
                            .SetProperty(state => state.Stage3RetryNotBeforeUtc, retry),
                        cancellationToken);
                if (attempts >= CategorisationSettings.MaximumFailedAttempts)
                {
                    CategorisationMetrics.BatchFailed("skipped");
                    logger.LogError("Stage 3 is skipped for user {UserId} until their decisions change.", ownerUserId);
                    return null;
                }
            }
            else
            {
                if (run.Current.Count == 0)
                {
                    return CategorisationSettings.RetryDelay(1);
                }

                attempts = run.Current.Max(item => item.FailedAttempts) + 1;
                DateTimeOffset? retry = now + CategorisationSettings.RetryDelay(attempts);
                var ids = run.Current.Select(item => item.Id).ToList();
                await dbContext.CategorisationWorkItems
                    .Where(item => ids.Contains(item.Id))
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(item => item.FailedAttempts, attempts)
                            .SetProperty(item => item.RetryNotBeforeUtc, retry),
                        cancellationToken);
            }

            CategorisationMetrics.BatchFailed("retried");
            return CategorisationSettings.RetryDelay(attempts);
        }
        catch (Exception exception)
        {
            logger.LogError(
                new RedactedException(exception), "The failure of run {RunId} could not be recorded.", run.RunId);
            return null;
        }
    }

    // A batch that failed every retry is stepped over, so it blocks nothing after it (FR-064).
    private async Task SkipExhaustedAsync(Run run, CancellationToken cancellationToken)
    {
        foreach (var item in run.Items
                     .Where(item => item.FailedAttempts >= CategorisationSettings.MaximumFailedAttempts)
                     .ToList())
        {
            var bulk = item.Kind != CategorisationWorkKind.Keys;
            var batch = bulk
                ? await ReadRowsAsync(
                    run,
                    query => Scope(query, item),
                    item.ResumeAfterDate is { } date && item.ResumeAfterId is { } id ? (date, id) : null,
                    cancellationToken,
                    AccountOf(item))
                : new Batch([], Full: false, Cursor: null);
            var rows = batch.Rows;
            var last = !batch.Full;
            await CommitAsync(
                run, [], dbContext => AdvanceAsync(dbContext, item.Id, batch.Cursor, last, cancellationToken), cancellationToken);
            CategorisationMetrics.BatchFailed("skipped");
            logger.LogError(
                "Work item {WorkItemId} of user {UserId} skipped a batch of {Count} transactions that kept failing.",
                item.Id,
                run.OwnerUserId,
                rows.Count);
            // The rest of the item, if any, is picked up by a later run.
            run.Items.Remove(item);
        }
    }

    private static List<string> Keys(
        IEnumerable<CategorisationWorkItem> items,
        TransactionDirection direction,
        Func<CategorisationWorkItem, string?> key) =>
        [.. items.Where(item => item.Direction == direction).Select(key).OfType<string>().Distinct(StringComparer.Ordinal)];

    private static string Path(IReadOnlyDictionary<Guid, string> paths, Guid? category) =>
        category is { } id && paths.TryGetValue(id, out var path) ? path : AllocationService.UnallocatedName;

    private static string FurthestStage(int furthest) =>
        furthest switch
        {
            0 => "none",
            1 => "stage_1",
            2 => "stages_1_2",
            _ => "stages_1_3",
        };

    private static async Task<MlEligibility> EligibilityAsync(
        AppDbContext dbContext,
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        var signals = await (
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
                && (transaction.AllocationSource == AllocationSource.Manual
                    || transaction.AutomaticStage == AutomaticStage.Exact)
                && transaction.CategoryNodeId != null
                && transaction.DescriptionKey != null
            select new { transaction.Direction, CategoryId = transaction.CategoryNodeId!.Value })
            .ToListAsync(cancellationToken);
        return MlActivation.Evaluate([.. signals.Select(signal => (signal.Direction, signal.CategoryId))]);
    }

    // Stage 3: retrain if the signals changed, then take every unallocated or ML transaction
    // through stages 1 to 3 (research R4).
    private async Task RunStage3Async(Run run, CancellationToken cancellationToken)
    {
        var (examples, eligibility) = await TrainingDataAsync(run.OwnerUserId, cancellationToken);
        var model = eligibility.IsActive
            ? await ModelAsync(run, examples, eligibility, cancellationToken)
            : null;
        if (model is null)
        {
            await DeleteModelAsync(run, resetRevision: false, cancellationToken);
        }

        (DateOnly Date, Guid Id)? after = null;
        while (true)
        {
            var batch = await ReadRowsAsync(
                run,
                query => model is null
                    ? query.Where(row => row.AutomaticStage == AutomaticStage.Ml)
                    : query.Where(row => row.CategoryNodeId == null || row.AutomaticStage == AutomaticStage.Ml),
                after,
                cancellationToken);
            var rows = batch.Rows;
            var changes = model is null
                ? await EvaluateAsync(run, rows, mlInactive: true, cancellationToken)
                : await ScoreAsync(run, rows, model, eligibility, cancellationToken);
            await CommitAsync(run, changes, _ => Task.CompletedTask, cancellationToken);
            if (!batch.Full)
            {
                break;
            }

            after = batch.Cursor;
        }

        await CompleteStage3Async(run, cancellationToken);
    }

    private async Task<List<Change>> ScoreAsync(
        Run run,
        IReadOnlyList<Row> rows,
        LoadedModel model,
        MlEligibility eligibility,
        CancellationToken cancellationToken)
    {
        var changes = new List<Change>();
        var unresolved = new List<(Row Row, PipelineDecision Decision, IReadOnlyList<LearningSignal> Match)>();
        foreach (var item in await DecideAsync(run, rows, withMatch: true, cancellationToken))
        {
            if (item.Decision.PassesOn)
            {
                unresolved.Add(item);
            }
            else if (Deterministic(item.Row, item.Decision) is { } change)
            {
                changes.Add(change);
            }
        }

        if (unresolved.Count == 0)
        {
            return changes;
        }

        run.Reached(AutomaticStage.Ml);
        var scores = model.Model.Score([.. unresolved.Select(item => new CategoryFeatures(
            item.Row.DescriptionKey,
            item.Row.MerchantKey,
            item.Row.Direction,
            item.Row.AccountId,
            item.Row.Amount,
            item.Row.Date,
            item.Match))]);
        var threshold = (double)model.ApplyThreshold;
        for (var index = 0; index < unresolved.Count; index++)
        {
            var (row, decision, match) = unresolved[index];
            var eligible = eligibility.For(row.Direction);
            // The match's own categories count for more; the weighted probability is the confidence (FR-010).
            var weighted = MatchWeighting.Apply(
                scores[index], match.Select(signal => signal.CategoryId).ToHashSet(), eligible);
            var held = row.Stage == AutomaticStage.Ml ? row.CategoryId : null;
            // A row an earlier stage categorised, now with no evidence, is judged afresh.
            var category = MlRetention.Decide(held, weighted, eligible, threshold);
            var prediction = MlActivation.Predict(weighted, eligible);
            if (category is null && prediction is not null)
            {
                CategorisationMetrics.Abstention("ml_below_threshold");
            }

            if (category is null)
            {
                RecordNotCertain(decision);
            }

            if (category == row.CategoryId && (category is null || held is not null))
            {
                if (category is { } kept)
                {
                    var confidence = Confidence.Stored(weighted.GetValueOrDefault(kept));
                    if (row.Confidence is null || Math.Abs(row.Confidence.Value - confidence) >= 0.0001m)
                    {
                        changes.Add(new Change(
                            row, kept, AutomaticStage.Ml, $"ML model {model.Version}", string.Empty, confidence, ConfidenceOnly: true));
                    }
                }

                continue;
            }

            if (category is { } chosen)
            {
                changes.Add(new Change(
                    row,
                    chosen,
                    AutomaticStage.Ml,
                    $"ML model {model.Version}",
                    FormattableString.Invariant($"confidence {weighted[chosen]:0.000}"),
                    Confidence.Stored(weighted[chosen])));
            }
            else
            {
                changes.Add(Unallocate(
                    row,
                    prediction is { } best
                        ? FormattableString.Invariant(
                            $"ML confidence {best.Probability:0.000} below {model.ApplyThreshold:0.00}")
                        : "no eligible category"));
            }
        }

        return changes;
    }

    private async Task<(List<TrainingExample> Examples, MlEligibility Eligibility)> TrainingDataAsync(
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await (
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
                && (transaction.AllocationSource == AllocationSource.Manual
                    || transaction.AutomaticStage == AutomaticStage.Exact)
                && transaction.CategoryNodeId != null
                && transaction.DescriptionKey != null
            select new
            {
                transaction.Id,
                transaction.DescriptionKey,
                transaction.MerchantKey,
                transaction.Direction,
                transaction.AccountId,
                transaction.Amount,
                transaction.TransactionDate,
                transaction.AllocationDecidedAtUtc,
                transaction.AllocationSource,
                CategoryId = transaction.CategoryNodeId!.Value,
            })
            .ToListAsync(cancellationToken);
        var signals = rows.Where(row => row.AllocationSource == AllocationSource.Manual).ToList();
        var today = Today();
        var merchantKeys = await EvidenceReader.MerchantKeysAsync(dbContext, ownerUserId, cancellationToken);

        // Each example's history is its match without its own signal, so it never informs itself (FR-012).
        var evidence = Evidence.FromSignals([.. signals.Select(signal => (
            signal.Direction,
            signal.MerchantKey,
            new LearningSignal(
                signal.Id,
                signal.CategoryId,
                signal.AllocationDecidedAtUtc ?? DateTimeOffset.MinValue,
                signal.TransactionDate,
                signal.DescriptionKey!,
                signal.Amount)))], merchantKeys);
        // Exact matches teach the model too, but are evidence for nothing (078 FR-008, FR-011).
        var examples = rows
            .Select(signal => new TrainingExample(
                new CategoryFeatures(
                    signal.DescriptionKey!,
                    signal.MerchantKey,
                    signal.Direction,
                    signal.AccountId,
                    signal.Amount,
                    signal.TransactionDate,
                    evidence.Match(signal.Direction, signal.DescriptionKey!, signal.MerchantKey, exclude: signal.Id)),
                signal.CategoryId,
                TrainingWeight.For(signal.TransactionDate, today),
                signal.AllocationSource != AllocationSource.Manual))
            .ToList();
        return (examples, MlActivation.Evaluate([.. rows.Select(row => (row.Direction, row.CategoryId))]));
    }

    // The model to score with: the stored one while the signals are unchanged, else a new one.
    private async Task<LoadedModel> ModelAsync(
        Run run,
        IReadOnlyList<TrainingExample> examples,
        MlEligibility eligibility,
        CancellationToken cancellationToken)
    {
        var changed = run.State.SignalsRevision != run.State.MlSignalsRevision;
        CategorisationModel? stored;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ownerUserId = run.OwnerUserId;
            stored = await dbContext.CategorisationModels
                .AsNoTracking()
                .SingleOrDefaultAsync(model => model.OwnerUserId == ownerUserId, cancellationToken);
        }

        // None stored includes a model the old precision target refused (078 FR-015).
        var retrain = changed || stored is null;
        ICategoryModel? loaded = null;
        if (stored is not null)
        {
            try
            {
                loaded = stored.FormatVersion == classifier.FormatVersion ? classifier.Load(stored.Model) : null;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    new RedactedException(exception), "The model of user {UserId} could not be loaded.", run.OwnerUserId);
            }

            if (loaded is null)
            {
                // Unusable: discard it and train another (FR-064).
                await DeleteModelAsync(run, resetRevision: true, cancellationToken);
                stored = null;
                retrain = true;
            }
        }

        if (!retrain)
        {
            return new LoadedModel(loaded!, stored!.ApplyThreshold, stored.ModelVersion);
        }

        var trained = await TrainAsync(run, examples, eligibility, cancellationToken);
        return await StoreAsync(run, trained, cancellationToken);
    }

    // One training at a time on this instance, renewing the lease while it waits or works, and
    // abandoned as soon as another run has taken the lease (research R2).
    private async Task<TrainedModel> TrainAsync(
        Run run,
        IReadOnlyList<TrainingExample> examples,
        MlEligibility eligibility,
        CancellationToken cancellationToken)
    {
        using var done = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var training = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, run.CancelToken);
        var renewal = RenewWhileAsync(run, training, done.Token);
        var started = Stopwatch.GetTimestamp();
        var outcome = "failed";
        try
        {
            await _trainingSlot.WaitAsync(training.Token);
            try
            {
                var trained = await Task.Run(
                    () => ModelTrainer.Train(
                        classifier, examples, eligibility, training.Token, steps => run.TrainingStepsDone = steps),
                    training.Token);
                outcome = "usable";
                return trained;
            }
            finally
            {
                _trainingSlot.Release();
            }
        }
        catch (OperationCanceledException)
            when (run.CancelRequested && !cancellationToken.IsCancellationRequested)
        {
            // The user cancelled: the new model is discarded and the previous one stays (FR-046).
            throw new RelearnCancelledException();
        }
        catch (OperationCanceledException)
            when (training.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new RunReplacedException();
        }
        finally
        {
            // A training given up part way is neither usable, unusable nor failed.
            if (!training.IsCancellationRequested)
            {
                CategorisationMetrics.TrainingFinished(outcome, Stopwatch.GetElapsedTime(started));
            }

            await done.CancelAsync();
            await renewal;
        }
    }

    private async Task RenewWhileAsync(Run run, CancellationTokenSource training, CancellationToken done)
    {
        try
        {
            while (true)
            {
                await NextLeaseCheckAsync(run, done);
                try
                {
                    BeforeLeaseRenewal?.Invoke();
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    await RenewAsync(dbContext, run, changed: false, done);
                }
                catch (Exception exception)
                    when (exception is not (OperationCanceledException or RunReplacedException))
                {
                    logger.LogWarning(
                        new RedactedException(exception), "The lease of run {RunId} was not renewed.", run.RunId);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (RunReplacedException)
        {
            await training.CancelAsync();
        }
    }

    // The next renewal is due, or a newer run here has just taken the lease.
    private async Task NextLeaseCheckAsync(Run run, CancellationToken done)
    {
        using var wake = CancellationTokenSource.CreateLinkedTokenSource(done);
        await Task.WhenAny(
            Task.Delay(LeaseRenewalInterval, timeProvider, wake.Token),
            run.LeaseCheck.WaitAsync(wake.Token));
        await wake.CancelAsync();
        done.ThrowIfCancellationRequested();
    }

    private async Task<LoadedModel> StoreAsync(Run run, TrainedModel trained, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var version = 0;
        await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var ownerUserId = run.OwnerUserId;
            var model = await dbContext.CategorisationModels
                .SingleOrDefaultAsync(item => item.OwnerUserId == ownerUserId, cancellationToken);
            if (model is null)
            {
                model = new CategorisationModel(ownerUserId);
                dbContext.CategorisationModels.Add(model);
            }

            model.Replace(
                trained.Model,
                classifier.FormatVersion,
                trained.Calibration,
                run.State.SignalsRevision,
                timeProvider.GetUtcNow());
            version = model.ModelVersion;
            await dbContext.SaveChangesAsync(cancellationToken);
            await RenewAsync(dbContext, run, changed: false, cancellationToken);
            await Owned(dbContext, run).ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.Stage3FailedAttempts, 0)
                    .SetProperty(state => state.Stage3RetryNotBeforeUtc, (DateTimeOffset?)null),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        return new LoadedModel(classifier.Load(trained.Model), trained.Calibration.Threshold, version);
    }

    // Discarding an unusable model also forces a retrain (FR-064).
    private async Task DeleteModelAsync(Run run, bool resetRevision, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var ownerUserId = run.OwnerUserId;
            await dbContext.CategorisationModels
                .Where(model => model.OwnerUserId == ownerUserId)
                .ExecuteDeleteAsync(cancellationToken);
            if (resetRevision)
            {
                await Owned(dbContext, run).ExecuteUpdateAsync(
                    setters => setters.SetProperty(state => state.MlSignalsRevision, 0L),
                    cancellationToken);
            }

            await RenewAsync(dbContext, run, changed: false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private async Task CompleteStage3Async(Run run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = run.OwnerUserId;
        var newest = run.NewestItemId;
        var signals = run.State.SignalsRevision;
        var actions = run.State.ManualActionsRevision;
        DateTimeOffset? overdueCompleted = run.IsOverdue ? timeProvider.GetUtcNow() : run.State.LastOverdueCompletedAtUtc;
        var completed = await Owned(dbContext, run).ExecuteUpdateAsync(
            setters => setters
                .SetProperty(state => state.MlSignalsRevision, signals)
                .SetProperty(state => state.MlManualActionsRevision, actions)
                // Rows an import or a delete left during this run still need scoring.
                .SetProperty(state => state.ScoringPending, state => dbContext.CategorisationWorkItems.Any(item =>
                    item.OwnerUserId == ownerUserId
                    && item.Id > newest
                    && item.FailedAttempts == 0))
                .SetProperty(state => state.Stage3FailedAttempts, 0)
                .SetProperty(state => state.Stage3RetryNotBeforeUtc, (DateTimeOffset?)null)
                .SetProperty(state => state.LastOverdueCompletedAtUtc, overdueCompleted),
            cancellationToken);
        if (completed == 0)
        {
            throw new RunReplacedException();
        }
    }

    // The full relearn: train, check the 13-month rule, then reallocate every non-manual transaction (FR-041).
    private async Task RelearnAsync(Run run, CancellationToken cancellationToken)
    {
        using var monitorStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var monitor = RelearnMonitorAsync(run, monitorStop.Token);
        try
        {
            if (await RunRelearnPhasesAsync(run, cancellationToken))
            {
                await EndRelearnAsync(run, RelearnState.Completed, cancellationToken);
            }
        }
        catch (RelearnCancelledException)
        {
            await EndRelearnAsync(run, RelearnState.Cancelled, CancellationToken.None);
        }
        finally
        {
            await monitorStop.CancelAsync();
            await monitor;
        }
    }

    // False when the user cancelled at a safe point and the relearn has ended cancelled.
    private async Task<bool> RunRelearnPhasesAsync(Run run, CancellationToken cancellationToken)
    {
        // Phase 1: retrain on every signal, whatever MlSignalsRevision says.
        var (examples, eligibility) = await TrainingDataAsync(run.OwnerUserId, cancellationToken);
        var mlSkipped = !eligibility.IsActive;
        await BeginRelearnPhaseAsync(
            run, RelearnPhase.Relearning, CategorisationSettings.RelearnTrainingSteps, mlSkipped, cancellationToken);
        LoadedModel? model = null;
        if (mlSkipped)
        {
            run.TrainingStepsDone = CategorisationSettings.RelearnTrainingSteps;
            await DeleteModelAsync(run, resetRevision: false, cancellationToken);
        }
        else
        {
            var trained = await TrainAsync(run, examples, eligibility, cancellationToken);
            // A cancel the monitor had not seen yet still discards the training (FR-046).
            if (await StopIfCancelledAsync(run, cancellationToken))
            {
                return false;
            }

            model = await StoreAsync(run, trained, cancellationToken);
        }

        if (await StopIfCancelledAsync(run, cancellationToken))
        {
            return false;
        }

        // Phase 2: read the user's whole evidence once and count what to reallocate. Read only.
        await BeginRelearnPhaseAsync(run, RelearnPhase.Checking, 0, mlSkipped: false, cancellationToken);
        var checkedOn = Today();
        var (evidence, total) = await ReadRelearnEvidenceAsync(run.OwnerUserId, cancellationToken);
        run.RelearnEvidence = evidence;
        if (await StopIfCancelledAsync(run, cancellationToken))
        {
            return false;
        }

        // Phase 3: batches of 500, newest first, each committed with its progress.
        await BeginRelearnPhaseAsync(run, RelearnPhase.Reallocating, total, mlSkipped: false, cancellationToken);
        (DateOnly Date, Guid Id)? after = null;
        while (true)
        {
            if (await StopIfCancelledAsync(run, cancellationToken))
            {
                return false;
            }

            var batch = await ReadRowsAsync(run, query => query, after, cancellationToken);
            await ReallocateBatchAsync(run, batch, model, eligibility, after, cancellationToken);
            if (!batch.Full)
            {
                break;
            }

            after = batch.Cursor;
        }

        await CompleteStage3Async(run, cancellationToken);
        run.CheckedOn = checkedOn;
        return true;
    }

    // One batch, retried as 074 retries a failing batch, then stepped over and counted as skipped (FR-064).
    private async Task ReallocateBatchAsync(
        Run run,
        Batch batch,
        LoadedModel? model,
        MlEligibility eligibility,
        (DateOnly Date, Guid Id)? after,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var changes = model is null
                    ? await EvaluateAsync(run, batch.Rows, mlInactive: true, cancellationToken)
                    : await ScoreAsync(run, batch.Rows, model, eligibility, cancellationToken);
                var done = run.RelearnDone + batch.Rows.Count;
                await CommitAsync(
                    run,
                    changes,
                    dbContext => RelearnProgressAsync(dbContext, run, done, run.RelearnSkipped, batch.Cursor, cancellationToken),
                    cancellationToken);
                run.RelearnDone = done;
                return;
            }
            catch (Exception exception)
                when (exception is not (OperationCanceledException or RunReplacedException or RelearnCancelledException))
            {
                CategorisationMetrics.BatchFailed(attempt >= CategorisationSettings.MaximumFailedAttempts ? "skipped" : "retried");
                logger.LogError(
                    new RedactedException(exception),
                    "A batch of {Count} transactions of full relearn {RelearnId} failed (attempt {Attempt}).",
                    batch.Rows.Count,
                    run.RunId,
                    attempt);
                if (attempt >= CategorisationSettings.MaximumFailedAttempts)
                {
                    var done = run.RelearnDone + batch.Rows.Count;
                    var skipped = run.RelearnSkipped + batch.Rows.Count;
                    await CommitAsync(
                        run,
                        [],
                        dbContext => RelearnProgressAsync(dbContext, run, done, skipped, batch.Cursor, cancellationToken),
                        cancellationToken);
                    run.RelearnDone = done;
                    run.RelearnSkipped = skipped;
                    return;
                }

                await Task.Delay(CategorisationSettings.RetryDelay(attempt), timeProvider, cancellationToken);
            }
        }
    }

    // Written inside the batch's own database transaction, so progress never runs ahead of the changes (FR-062).
    private async Task RelearnProgressAsync(
        AppDbContext dbContext,
        Run run,
        int done,
        int skipped,
        (DateOnly Date, Guid Id)? cursor,
        CancellationToken cancellationToken)
    {
        var ownerUserId = run.OwnerUserId;
        var runId = run.RunId;
        DateTimeOffset? now = timeProvider.GetUtcNow();
        DateOnly? date = cursor?.Date;
        Guid? id = cursor?.Id;
        var written = await dbContext.CategorisationRelearns
            .Where(item => item.OwnerUserId == ownerUserId
                && item.RelearnId == runId
                && (item.State == RelearnState.Running || item.State == RelearnState.Cancelling))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Done, done)
                    .SetProperty(item => item.Skipped, skipped)
                    .SetProperty(item => item.ResumeAfterDate, date)
                    .SetProperty(item => item.ResumeAfterId, id)
                    .SetProperty(item => item.HeartbeatAtUtc, now),
                cancellationToken);
        if (written == 0)
        {
            throw new RunReplacedException();
        }

        await BumpRelearnRevisionAsync(dbContext, ownerUserId, cancellationToken);
        run.LastBeatTimestamp = Stopwatch.GetTimestamp();
    }

    private async Task BeginRelearnPhaseAsync(
        Run run,
        RelearnPhase phase,
        int total,
        bool mlSkipped,
        CancellationToken cancellationToken)
    {
        var ownerUserId = run.OwnerUserId;
        var runId = run.RunId;
        DateTimeOffset? now = timeProvider.GetUtcNow();
        var training = phase == RelearnPhase.Relearning;
        run.RelearnDone = 0;
        run.TrainingStepsDone = mlSkipped ? total : 0;
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var written = await dbContext.CategorisationRelearns
                .Where(item => item.OwnerUserId == ownerUserId
                    && item.RelearnId == runId
                    && (item.State == RelearnState.Running || item.State == RelearnState.Cancelling))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.Phase, (RelearnPhase?)phase)
                        .SetProperty(item => item.Done, mlSkipped ? total : 0)
                        .SetProperty(item => item.Total, total)
                        .SetProperty(item => item.MlSkipped, item => mlSkipped || (item.MlSkipped && !training))
                        .SetProperty(item => item.HeartbeatAtUtc, now),
                    cancellationToken);
            if (written == 0)
            {
                throw new RunReplacedException();
            }

            await BumpRelearnRevisionAsync(dbContext, ownerUserId, cancellationToken);
            await RenewAsync(dbContext, run, changed: false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        run.LastBeatTimestamp = Stopwatch.GetTimestamp();
        logger.LogInformation("Full relearn {RelearnId} is now in phase {Phase}.", runId, phase);
    }

    // The safe point: when the user has cancelled, ends the relearn cancelled and tells the caller to stop.
    private async Task<bool> StopIfCancelledAsync(Run run, CancellationToken cancellationToken)
    {
        if (!run.CancelRequested && !await IsCancellingAsync(run, cancellationToken))
        {
            return false;
        }

        await EndRelearnAsync(run, RelearnState.Cancelled, cancellationToken);
        return true;
    }

    private async Task<bool> IsCancellingAsync(Run run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ownerUserId = run.OwnerUserId;
        var runId = run.RunId;
        return await dbContext.CategorisationRelearns
            .AsNoTracking()
            .AnyAsync(
                item => item.OwnerUserId == ownerUserId
                    && item.RelearnId == runId
                    && item.State == RelearnState.Cancelling,
                cancellationToken);
    }

    // Completed and cancelled are decided by one conditional update, so only one wins (FR-045).
    private async Task EndRelearnAsync(Run run, RelearnState outcome, CancellationToken cancellationToken)
    {
        var ownerUserId = run.OwnerUserId;
        var runId = run.RunId;
        DateTimeOffset? now = timeProvider.GetUtcNow();
        DateOnly? checkedOn = outcome == RelearnState.Completed ? run.CheckedOn : null;
        var ended = false;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var strategy = dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                var cancelling = outcome == RelearnState.Cancelled;
                ended = await dbContext.CategorisationRelearns
                    .Where(item => item.OwnerUserId == ownerUserId
                        && item.RelearnId == runId
                        && (item.State == RelearnState.Cancelling
                            || (!cancelling && item.State == RelearnState.Running)))
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(item => item.State, outcome)
                            .SetProperty(item => item.EndedAtUtc, now),
                        cancellationToken) > 0;
                if (ended)
                {
                    // After a cancelled or failed run the daily check still applies the 13-month rule (FR-007).
                    await dbContext.CategorisationStates
                        .Where(state => state.OwnerUserId == ownerUserId)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(state => state.RelearnRevision, state => state.RelearnRevision + 1)
                                .SetProperty(
                                    state => state.AgeRuleCheckedOn,
                                    state => checkedOn ?? state.AgeRuleCheckedOn)
                                .SetProperty(state => state.ViewChangesPending, true),
                            cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });

            if (ended)
            {
                await PublishRelearnAsync(dbContext, ownerUserId, cancellationToken);
            }
        }

        if (ended)
        {
            CategorisationMetrics.RelearnEnded(outcome.ToString().ToLowerInvariant());
            logger.LogInformation(
                "Full relearn {RelearnId} for user {UserId} ended {Outcome}: {Done} transactions done, {Skipped} skipped.",
                runId,
                ownerUserId,
                outcome,
                run.RelearnDone,
                run.RelearnSkipped);

            // The Budget lists refetch once the relearn has ended (FR-047).
            await BumpViewAsync(run, CancellationToken.None);
        }
    }

    private async Task<TimeSpan?> FailRelearnAsync(Run run)
    {
        try
        {
            await EndRelearnAsync(run, RelearnState.Failed, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                new RedactedException(exception), "The failure of full relearn {RelearnId} could not be recorded.", run.RunId);
        }

        // A failed relearn is never retried or resumed (FR-049): the user starts another.
        return null;
    }

    // Every 2 s for the whole relearn: sees a cancel, writes training progress, and touches the row and
    // the lease at least every 5 s (SC-008). It writes only while the relearn is Running or Cancelling.
    private async Task RelearnMonitorAsync(Run run, CancellationToken stopping)
    {
        try
        {
            using var timer = new PeriodicTimer(CategorisationSettings.RelearnCancelPollInterval, timeProvider);
            var written = -1;
            while (await timer.WaitForNextTickAsync(stopping))
            {
                try
                {
                    if (!run.CancelRequested && await IsCancellingAsync(run, stopping))
                    {
                        run.RequestCancel();
                    }

                    var steps = run.TrainingStepsDone;
                    // Beat on the last tick before the interval ends, so no gap is longer than it (SC-008).
                    var due = Stopwatch.GetElapsedTime(run.LastBeatTimestamp)
                        >= CategorisationSettings.RelearnHeartbeatInterval - CategorisationSettings.RelearnCancelPollInterval;
                    if (steps != written || due)
                    {
                        await TouchRelearnAsync(run, steps, stopping);
                        written = steps;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(
                        new RedactedException(exception), "The progress of full relearn {RelearnId} was not written.", run.RunId);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task TouchRelearnAsync(Run run, int trainingSteps, CancellationToken cancellationToken)
    {
        var ownerUserId = run.OwnerUserId;
        var runId = run.RunId;
        DateTimeOffset? now = timeProvider.GetUtcNow();
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var inTraining = await dbContext.CategorisationRelearns
                .Where(item => item.OwnerUserId == ownerUserId
                    && item.RelearnId == runId
                    && item.Phase == RelearnPhase.Relearning
                    && (item.State == RelearnState.Running || item.State == RelearnState.Cancelling))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.Done, trainingSteps)
                        .SetProperty(item => item.HeartbeatAtUtc, now),
                    cancellationToken);
            var touched = inTraining > 0 || await dbContext.CategorisationRelearns
                .Where(item => item.OwnerUserId == ownerUserId
                    && item.RelearnId == runId
                    && (item.State == RelearnState.Running || item.State == RelearnState.Cancelling))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(item => item.HeartbeatAtUtc, now),
                    cancellationToken) > 0;
            if (touched)
            {
                await BumpRelearnRevisionAsync(dbContext, ownerUserId, cancellationToken);
                await RenewAsync(dbContext, run, changed: false, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });
        run.LastBeatTimestamp = Stopwatch.GetTimestamp();
    }

    // The user's learning signals as in-memory evidence for the whole reallocation, and how many
    // non-manual transactions there are to reallocate (data-model.md CategorisationRelearns Total).
    private async Task<(Evidence Evidence, int Total)> ReadRelearnEvidenceAsync(
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var owned =
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
            select transaction;
        var signals = await owned
            .Where(row => row.AllocationSource == AllocationSource.Manual
                && row.CategoryNodeId != null
                && row.DescriptionKey != null)
            .Select(row => new
            {
                row.Id,
                row.Direction,
                row.DescriptionKey,
                row.MerchantKey,
                row.AllocationDecidedAtUtc,
                row.TransactionDate,
                row.Amount,
                CategoryId = row.CategoryNodeId!.Value,
            })
            .ToListAsync(cancellationToken);
        var known = await owned
            .Where(row => row.MerchantKey != null)
            .Select(row => row.MerchantKey!)
            .Distinct()
            .ToListAsync(cancellationToken);
        var total = await owned
            .CountAsync(
                row => row.DescriptionKey != null
                    && (row.AllocationSource == AllocationSource.Automatic
                        || (row.AllocationSource == null && row.CategoryNodeId == null)),
                cancellationToken);
        return (
            Evidence.FromSignals(
                [.. signals.Select(row => (
                    row.Direction,
                    row.MerchantKey,
                    new LearningSignal(
                        row.Id,
                        row.CategoryId,
                        row.AllocationDecidedAtUtc ?? DateTimeOffset.MinValue,
                        row.TransactionDate,
                        row.DescriptionKey!,
                        row.Amount)))],
                known.ToHashSet(StringComparer.Ordinal)),
            total);
    }

    private sealed class RunReplacedException : Exception;

    private sealed class RelearnCancelledException : Exception;

    private sealed record LoadedModel(ICategoryModel Model, decimal ApplyThreshold, int Version);

    private sealed record Row(
        Guid Id,
        DateOnly Date,
        string Description,
        decimal Amount,
        TransactionDirection Direction,
        Guid AccountId,
        string DescriptionKey,
        string? MerchantKey,
        Guid? CategoryId,
        AllocationSource? Source,
        AutomaticStage? Stage,
        int Version,
        decimal? Confidence);

    /// <param name="Confidence">Stored with the allocation; null when it returns to Unallocated.</param>
    /// <param name="ConfidenceOnly">The allocation stays; only its stored confidence changes (FR-023).</param>
    private sealed record Change(
        Row Row,
        Guid? CategoryId,
        AutomaticStage Stage,
        string StageText,
        string Evidence,
        decimal? Confidence = null,
        bool ConfidenceOnly = false);

    private sealed class Run(
        string ownerUserId,
        Guid runId,
        string trigger,
        CategorisationState state,
        List<CategorisationWorkItem> items,
        bool includesStage3,
        bool isOverdue)
    {
        public string OwnerUserId { get; } = ownerUserId;

        public Guid RunId { get; } = runId;

        /// <summary>Released when a newer run on this instance takes the lease.</summary>
        public SemaphoreSlim LeaseCheck { get; } = new(0);

        public string Trigger { get; } = trigger;

        /// <summary>The user's state as this run took it.</summary>
        public CategorisationState State { get; } = state;

        public List<CategorisationWorkItem> Items { get; } = items;

        public long NewestItemId { get; } = items.Count == 0 ? 0 : items[^1].Id;

        public bool IncludesStage3 { get; } = includesStage3;

        public bool IsOverdue { get; } = isOverdue;

        public bool InStage3 { get; set; }

        /// <summary>Set by the relearn monitor when the user cancelled; checked at every safe point (FR-046).</summary>
        public volatile bool CancelRequested;

        private readonly CancellationTokenSource _cancel = new();

        /// <summary>Cancelled with <see cref="CancelRequested"/>, to stop a training in progress.</summary>
        public CancellationToken CancelToken => _cancel.Token;

        public void RequestCancel()
        {
            CancelRequested = true;
            _cancel.Cancel();
        }

        /// <summary>Training steps done, as the trainer reports them from its own thread.</summary>
        public volatile int TrainingStepsDone;

        /// <summary>The phase's committed progress, kept so a retried batch never counts twice.</summary>
        public int RelearnDone { get; set; }

        public int RelearnSkipped { get; set; }

        public long LastBeatTimestamp { get; set; } = Stopwatch.GetTimestamp();

        /// <summary>The user's whole evidence, read once by the Checking phase (FR-041).</summary>
        public Evidence? RelearnEvidence { get; set; }

        /// <summary>The day the Checking phase ran, recorded when the relearn completes (FR-007).</summary>
        public DateOnly? CheckedOn { get; set; }

        /// <summary>Stage 1 and 2 left transactions for step 3, which a later stage 3 run scores.</summary>
        public bool NeedsScoring { get; set; }

        /// <summary>A full relearn: its changes say so in the audit trail (FR-050).</summary>
        public bool IsRelearn => Trigger == "relearn";

        /// <summary>The owner's merchant keys with a decision, as this run first read them.</summary>
        public IReadOnlyList<string>? DecidedMerchantKeys { get; set; }

        /// <summary>Every merchant key of the owner, as this run first read them (078).</summary>
        public IReadOnlySet<string>? MerchantKeys { get; set; }

        /// <summary>Whether no model exists or is coming, as this run first found it.</summary>
        public bool? NoModelToWaitFor { get; set; }

        /// <summary>The items being worked on, which a failure counts against.</summary>
        public IReadOnlyList<CategorisationWorkItem> Current { get; set; } = [];

        public int Furthest { get; private set; }

        public void Reached(AutomaticStage stage) => Furthest = Math.Max(Furthest, (int)stage + 1);
    }
}

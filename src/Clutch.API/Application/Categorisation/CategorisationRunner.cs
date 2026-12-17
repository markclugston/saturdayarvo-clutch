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
            retryAfter = await RecordFailureAsync(run, CancellationToken.None);
        }
        finally
        {
            CategorisationMetrics.RunFinished(
                run.Trigger, FurthestStage(run.Furthest), outcome, Stopwatch.GetElapsedTime(started));
            _leaseChecks.TryRemove(KeyValuePair.Create(run.OwnerUserId, run.LeaseCheck));
            await ReleaseAsync(run);
        }

        return new RunResult(outcome, run.IsOverdue, retryAfter);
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
        if (items.Count == 0 && !includeStage3)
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

        var runId = Guid.NewGuid();
        long? maxItemId = items.Count == 0 ? 0 : items[^1].Id;
        var replaces = fromSignal || overdue;
        DateTimeOffset? expiry = now + CategorisationSettings.LeaseLifetime;
        var taken = await dbContext.CategorisationStates
            .Where(item => item.OwnerUserId == ownerUserId
                && (item.RunId == null
                    || item.RunLeaseExpiresAtUtc < now
                    || (!item.RunIsOverdue
                        && (replaces
                            || item.RunWorkItemId < maxItemId
                            || (includeStage3 && !item.RunIncludesStage3)))))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.RunId, (Guid?)runId)
                    .SetProperty(item => item.RunIsOverdue, overdue)
                    .SetProperty(item => item.RunIncludesStage3, includeStage3)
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

    private async Task WorkAsync(Run run, CancellationToken cancellationToken)
    {
        await SkipExhaustedAsync(run, cancellationToken);
        var keys = run.Items.Where(item => item.Kind == CategorisationWorkKind.Keys).ToList();
        if (keys.Count > 0)
        {
            run.Current = keys;
            await ProcessKeysAsync(run, keys, cancellationToken);
            run.Current = [];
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
                row.AllocationVersion))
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
        foreach (var (row, decision) in await DecideAsync(run, rows, cancellationToken))
        {
            if (Deterministic(row, decision) is { } change)
            {
                changes.Add(change);
            }
            else if (decision.PassesOn && row.Source == AllocationSource.Automatic
                && (row.Stage != AutomaticStage.Ml || mlInactive))
            {
                changes.Add(Unallocate(row, row.Stage == AutomaticStage.Ml ? "ML inactive" : "no evidence"));
            }
        }

        return changes;
    }

    private async Task<List<(Row Row, PipelineDecision Decision)>> DecideAsync(
        Run run,
        IReadOnlyList<Row> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Read once per run: they change only by a manual action, whose work starts a newer run
        // (query review F3).
        run.DecidedMerchantKeys ??= await EvidenceReader.DecidedMerchantKeysAsync(
            dbContext, run.OwnerUserId, cancellationToken);
        var evidence = await EvidenceReader.ReadAsync(
            dbContext,
            run.OwnerUserId,
            [.. rows.Select(row => row.DescriptionKey).Distinct(StringComparer.Ordinal)],
            [.. rows.Select(row => row.MerchantKey).OfType<string>().Distinct(StringComparer.Ordinal)],
            run.DecidedMerchantKeys,
            cancellationToken);
        return [.. rows.Select(row =>
        {
            var decision = evidence.Decide(row.Direction, row.DescriptionKey, row.MerchantKey);
            run.Reached(decision.StageReached);
            return (row, decision);
        })];
    }

    // The change a stage 1 or 2 result, or an ambiguous key, makes; null when there is none.
    private static Change? Deterministic(Row row, PipelineDecision decision)
    {
        if (decision is { CategoryId: { } category, Stage: { } stage, Evidence: { } evidence })
        {
            var matching = $"{evidence.Agreeing} of {evidence.Considered} matching decisions for ";
            return row.CategoryId == category && row.Source == AllocationSource.Automatic && row.Stage == stage
                ? null
                : new Change(
                    row,
                    category,
                    stage,
                    $"{CategorisationAuditWriter.StageName(stage)}",
                    matching + (stage == AutomaticStage.Exact ? "this description" : $"merchant {decision.Merchant}"));
        }

        if (decision.Ambiguous is not { } ambiguous)
        {
            return null;
        }

        var description = ambiguous == AmbiguousKey.Description;
        CategorisationMetrics.Abstention(description ? "ambiguous_description" : "ambiguous_merchant");
        return row.Source == AllocationSource.Automatic
            ? Unallocate(row, description ? "description ambiguous" : "merchant ambiguous")
            : null;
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
                         .GroupBy(change => (change.CategoryId, change.Stage, change.Row.Version, Previous: change.Row.CategoryId))
                         .OrderBy(group => group.Min(change => new SqlGuid(change.Row.Id))))
            {
                applied.AddRange(await UpdateAsync(dbContext, [.. group], now, cancellationToken));
            }

            foreach (var change in applied.Where(change => change.Row.CategoryId != change.CategoryId))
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
                    change.Evidence));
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

        foreach (var change in applied.Where(change => change.Row.CategoryId != change.CategoryId))
        {
            CategorisationMetrics.Change(
                change.Stage,
                change.CategoryId is null ? "unallocated" : change.Row.CategoryId is null ? "applied" : "changed");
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
                && transaction.AllocationSource == AllocationSource.Manual
                && transaction.CategoryNodeId != null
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
        var unresolved = new List<Row>();
        foreach (var (row, decision) in await DecideAsync(run, rows, cancellationToken))
        {
            if (decision.PassesOn)
            {
                unresolved.Add(row);
            }
            else if (Deterministic(row, decision) is { } change)
            {
                changes.Add(change);
            }
        }

        if (unresolved.Count == 0)
        {
            return changes;
        }

        run.Reached(AutomaticStage.Ml);
        var scores = model.Model.Score([.. unresolved.Select(row => new CategoryFeatures(
            row.DescriptionKey, row.MerchantKey, row.Direction, row.AccountId, row.Amount))]);
        var threshold = (double)model.ApplyThreshold;
        for (var index = 0; index < unresolved.Count; index++)
        {
            var row = unresolved[index];
            var eligible = eligibility.For(row.Direction);
            var held = row.Stage == AutomaticStage.Ml ? row.CategoryId : null;
            // A row an earlier stage categorised, now with no evidence, is judged afresh.
            var category = MlRetention.Decide(held, scores[index], eligible, threshold);
            var prediction = MlActivation.Predict(scores[index], eligible);
            if (category is null && prediction is not null)
            {
                CategorisationMetrics.Abstention("ml_below_threshold");
            }

            if (category == row.CategoryId)
            {
                continue;
            }

            if (category is { } chosen)
            {
                changes.Add(new Change(
                    row,
                    chosen,
                    AutomaticStage.Ml,
                    $"ML model {model.Version}",
                    FormattableString.Invariant($"confidence {scores[index][chosen]:0.000}")));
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
        var signals = await (
            from transaction in dbContext.Transactions.AsNoTracking()
            join account in dbContext.Accounts on transaction.AccountId equals account.Id
            where account.OwnerUserId == ownerUserId
                && transaction.AllocationSource == AllocationSource.Manual
                && transaction.CategoryNodeId != null
                && transaction.DescriptionKey != null
            select new
            {
                transaction.DescriptionKey,
                transaction.MerchantKey,
                transaction.Direction,
                transaction.AccountId,
                transaction.Amount,
                transaction.TransactionDate,
                CategoryId = transaction.CategoryNodeId!.Value,
            })
            .ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var examples = signals
            .Select(signal => new TrainingExample(
                new CategoryFeatures(
                    signal.DescriptionKey!, signal.MerchantKey, signal.Direction, signal.AccountId, signal.Amount),
                signal.CategoryId,
                TrainingWeight.For(signal.TransactionDate, today)))
            .ToList();
        return (examples, MlActivation.Evaluate([.. signals.Select(signal => (signal.Direction, signal.CategoryId))]));
    }

    // The model to score with: the stored one while the signals are unchanged, else a new one.
    // Null when there is none that passed calibration.
    private async Task<LoadedModel?> ModelAsync(
        Run run,
        IReadOnlyList<TrainingExample> examples,
        MlEligibility eligibility,
        CancellationToken cancellationToken)
    {
        var retrain = run.State.SignalsRevision != run.State.MlSignalsRevision;
        CategorisationModel? stored;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ownerUserId = run.OwnerUserId;
            stored = await dbContext.CategorisationModels
                .AsNoTracking()
                .SingleOrDefaultAsync(model => model.OwnerUserId == ownerUserId, cancellationToken);
        }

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
            return stored is null ? null : new LoadedModel(loaded!, stored.ApplyThreshold, stored.ModelVersion);
        }

        var trained = await TrainAsync(run, examples, eligibility, cancellationToken);
        return trained is null ? null : await StoreAsync(run, trained, cancellationToken);
    }

    // One training at a time on this instance, renewing the lease while it waits or works, and
    // abandoned as soon as another run has taken the lease (research R2).
    private async Task<TrainedModel?> TrainAsync(
        Run run,
        IReadOnlyList<TrainingExample> examples,
        MlEligibility eligibility,
        CancellationToken cancellationToken)
    {
        using var done = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var training = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var renewal = RenewWhileAsync(run, training, done.Token);
        var started = Stopwatch.GetTimestamp();
        var outcome = "failed";
        try
        {
            await _trainingSlot.WaitAsync(training.Token);
            try
            {
                var trained = await Task.Run(
                    () => ModelTrainer.Train(classifier, examples, eligibility, training.Token), training.Token);
                outcome = trained is null ? "unusable" : "usable";
                return trained;
            }
            finally
            {
                _trainingSlot.Release();
            }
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

    // Discarding an unusable model also forces a retrain; failing calibration does not (FR-033, FR-064).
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

    private sealed class RunReplacedException : Exception;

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
        int Version);

    private sealed record Change(Row Row, Guid? CategoryId, AutomaticStage Stage, string StageText, string Evidence);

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

        /// <summary>The owner's merchant keys with a decision, as this run first read them.</summary>
        public IReadOnlyList<string>? DecidedMerchantKeys { get; set; }

        /// <summary>The items being worked on, which a failure counts against.</summary>
        public IReadOnlyList<CategorisationWorkItem> Current { get; set; } = [];

        public int Furthest { get; private set; }

        public void Reached(AutomaticStage stage) => Furthest = Math.Max(Furthest, (int)stage + 1);
    }
}

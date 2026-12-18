using Clutch.API.Application.Budget;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Categorisation;

/// <summary>What the Budget page shows of a full relearn (contracts/api.md): no transaction or category data.</summary>
public sealed record RelearnStatus(
    Guid RelearnId,
    string State,
    string? Phase,
    bool MlSkipped,
    int Done,
    int Total,
    int Skipped,
    DateTimeOffset? EndedAtUtc);

/// <summary>
/// Status, start and cancel of the caller's own full relearn. The run itself is the categorisation
/// runner's; these only change the stored row by conditional updates and wake the worker (FR-041, FR-045).
/// </summary>
public sealed class RelearnService(
    AppDbContext dbContext,
    CategorisationWork work,
    CategorisationSignal signal,
    BudgetEventsHub events,
    TimeProvider timeProvider,
    ILogger<RelearnService> logger)
{
    /// <summary>Null when the user has never started one.</summary>
    public async Task<RelearnStatus?> GetAsync(string ownerUserId, CancellationToken cancellationToken) =>
        ToStatus(await ReadAsync(ownerUserId, cancellationToken));

    /// <summary>The new relearn, or the one already waiting, running or cancelling: never a second.</summary>
    public async Task<RelearnStatus> StartAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        await work.EnsureStateAsync(ownerUserId, cancellationToken);
        var started = false;
        for (var attempt = 0; attempt < 3 && !started; attempt++)
        {
            var current = await ReadAsync(ownerUserId, cancellationToken);
            if (current is { IsActive: true })
            {
                return ToStatus(current)!;
            }

            started = current is null
                ? await InsertAsync(ownerUserId, cancellationToken)
                : await ReplaceAsync(ownerUserId, current.RelearnId, cancellationToken);
        }

        var row = await ReadAsync(ownerUserId, cancellationToken);
        if (started)
        {
            logger.LogInformation("A full relearn was requested by user {UserId}.", ownerUserId);
            await PublishAsync(ownerUserId, cancellationToken);
            signal.Raise(ownerUserId, "relearn");
        }

        return ToStatus(row)!;
    }

    /// <summary>Null when the user has no relearn row.</summary>
    public async Task<RelearnStatus?> CancelAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        var current = await ReadAsync(ownerUserId, cancellationToken);
        if (current is null)
        {
            return null;
        }

        var id = current.RelearnId;
        DateTimeOffset? now = timeProvider.GetUtcNow();
        var endedWaiting = false;
        var changed = await InTransactionAsync(
            async () =>
            {
                // A waiting relearn has no batch or training to finish, so it ends at once (FR-045).
                var cancelled = await dbContext.CategorisationRelearns
                    .Where(relearn => relearn.OwnerUserId == ownerUserId
                        && relearn.RelearnId == id
                        && relearn.State == RelearnState.Waiting)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(relearn => relearn.State, RelearnState.Cancelled)
                            .SetProperty(relearn => relearn.EndedAtUtc, now),
                        cancellationToken);
                endedWaiting = cancelled > 0;
                if (endedWaiting)
                {
                    return true;
                }

                return await dbContext.CategorisationRelearns
                    .Where(relearn => relearn.OwnerUserId == ownerUserId
                        && relearn.RelearnId == id
                        && relearn.State == RelearnState.Running)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(relearn => relearn.State, RelearnState.Cancelling)
                            .SetProperty(relearn => relearn.CancelRequestedAtUtc, now),
                        cancellationToken) > 0;
            },
            ownerUserId,
            cancellationToken);
        if (changed)
        {
            logger.LogInformation("A full relearn was cancelled by user {UserId}.", ownerUserId);
            if (endedWaiting)
            {
                // A running relearn is counted by its run, when it stops.
                CategorisationMetrics.RelearnEnded("cancelled");
            }

            await PublishAsync(ownerUserId, cancellationToken);
        }

        return ToStatus(await ReadAsync(ownerUserId, cancellationToken));
    }

    private Task<CategorisationRelearn?> ReadAsync(string ownerUserId, CancellationToken cancellationToken) =>
        dbContext.CategorisationRelearns
            .AsNoTracking()
            .SingleOrDefaultAsync(relearn => relearn.OwnerUserId == ownerUserId, cancellationToken);

    private async Task<bool> InsertAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        try
        {
            return await InTransactionAsync(
                async () =>
                {
                    dbContext.CategorisationRelearns.Add(CategorisationRelearn.Start(ownerUserId, timeProvider.GetUtcNow()));
                    await dbContext.SaveChangesAsync(cancellationToken);
                    return true;
                },
                ownerUserId,
                cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Another press created it first.
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    // Replaces an ended relearn only, and only the one this press read (a repeat press changes nothing).
    private Task<bool> ReplaceAsync(string ownerUserId, Guid relearnId, CancellationToken cancellationToken)
    {
        var newId = Guid.NewGuid();
        DateTimeOffset? requested = timeProvider.GetUtcNow();
        return InTransactionAsync(
            async () => await dbContext.CategorisationRelearns
                .Where(relearn => relearn.OwnerUserId == ownerUserId
                    && relearn.RelearnId == relearnId
                    && (relearn.State == RelearnState.Completed
                        || relearn.State == RelearnState.Cancelled
                        || relearn.State == RelearnState.Failed))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(relearn => relearn.RelearnId, newId)
                        .SetProperty(relearn => relearn.State, RelearnState.Waiting)
                        .SetProperty(relearn => relearn.Phase, (RelearnPhase?)null)
                        .SetProperty(relearn => relearn.MlSkipped, false)
                        .SetProperty(relearn => relearn.Done, 0)
                        .SetProperty(relearn => relearn.Total, 0)
                        .SetProperty(relearn => relearn.Skipped, 0)
                        .SetProperty(relearn => relearn.RequestedAtUtc, requested!.Value)
                        .SetProperty(relearn => relearn.StartedAtUtc, (DateTimeOffset?)null)
                        .SetProperty(relearn => relearn.HeartbeatAtUtc, (DateTimeOffset?)null)
                        .SetProperty(relearn => relearn.CancelRequestedAtUtc, (DateTimeOffset?)null)
                        .SetProperty(relearn => relearn.EndedAtUtc, (DateTimeOffset?)null)
                        .SetProperty(relearn => relearn.ResumeAfterDate, (DateOnly?)null)
                        .SetProperty(relearn => relearn.ResumeAfterId, (Guid?)null),
                    cancellationToken) > 0,
            ownerUserId,
            cancellationToken);
    }

    // The relearn row and the revision pages follow change together (data-model.md).
    private async Task<bool> InTransactionAsync(
        Func<Task<bool>> change,
        string ownerUserId,
        CancellationToken cancellationToken)
    {
        var changed = false;
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            changed = await change();
            if (changed)
            {
                await dbContext.CategorisationStates
                    .Where(state => state.OwnerUserId == ownerUserId)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(state => state.RelearnRevision, state => state.RelearnRevision + 1),
                        cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });
        return changed;
    }

    // Open pages on this instance hear at once; those elsewhere hear within a second.
    private async Task PublishAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        var revision = await dbContext.CategorisationStates
            .AsNoTracking()
            .Where(state => state.OwnerUserId == ownerUserId)
            .Select(state => state.RelearnRevision)
            .SingleOrDefaultAsync(cancellationToken);
        events.PublishRelearn(ownerUserId, revision);
    }

    private static RelearnStatus? ToStatus(CategorisationRelearn? relearn) =>
        relearn is null
            ? null
            : new RelearnStatus(
                relearn.RelearnId,
                relearn.State.ToString(),
                relearn.Phase?.ToString(),
                relearn.MlSkipped,
                relearn.Done,
                relearn.Total,
                relearn.Skipped,
                relearn.EndedAtUtc);
}

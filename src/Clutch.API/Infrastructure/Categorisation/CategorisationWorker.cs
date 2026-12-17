using System.Collections.Concurrent;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Infrastructure.Categorisation;

/// <summary>
/// Starts engine runs: at once for work this instance took, and by one poll every few seconds for
/// work from other instances, ML due times and resume after a restart (research R4).
/// </summary>
public sealed class CategorisationWorker(
    CategorisationRunner runner,
    CategorisationSignal signal,
    CategorisationBackfill backfill,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<CategorisationWorker> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<Task, bool> _runs = new();
    private readonly UserRunGate _gate = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            await Task.WhenAll(
                BackfillUntilDoneAsync(stoppingToken),
                FollowSignalsAsync(stoppingToken),
                PollAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        await Task.WhenAll(_runs.Keys);
    }

    /// <summary>One query for every user with work, an expired lease or stage 3 due.</summary>
    public async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = timeProvider.GetUtcNow();
        var ready = dbContext.CategorisationWorkItems
            .Where(item => item.RetryNotBeforeUtc == null || item.RetryNotBeforeUtc <= now);
        var candidates = await dbContext.CategorisationStates
            .AsNoTracking()
            .Where(state => state.ScoringPending
                || state.ViewChangesPending
                || state.SignalsRevision != state.MlSignalsRevision
                || (state.RunId != null && state.RunLeaseExpiresAtUtc < now)
                || ready.Any(item => item.OwnerUserId == state.OwnerUserId))
            .Select(state => new
            {
                State = state,
                NewestItemId = ready.Where(item => item.OwnerUserId == state.OwnerUserId)
                    .Max(item => (long?)item.Id),
            })
            .ToListAsync(cancellationToken);
        CategorisationMetrics.SetPendingUsers(candidates.Count(candidate => candidate.NewestItemId is not null));
        foreach (var candidate in candidates)
        {
            var state = candidate.State;
            var free = state.RunId is null || state.RunLeaseExpiresAtUtc < now;
            // Whether ML is active is checked by the run; here an overdue run only has to be tried.
            var stage3 = Stage3Schedule.Evaluate(state, now, mlActive: true);
            var due = stage3 is Stage3Status.Due or Stage3Status.Overdue;
            var newWork = candidate.NewestItemId is { } newest
                && (free || (!state.RunIsOverdue && state.RunWorkItemId < newest));
            var newStage3 = due && (free || (!state.RunIsOverdue && !state.RunIncludesStage3));
            var abandoned = free && (state.RunId is not null || state.ViewChangesPending);
            if (newWork || newStage3 || abandoned)
            {
                Start(state.OwnerUserId, "resume", fromSignal: false, cancellationToken);
            }
        }
    }

    private async Task BackfillUntilDoneAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                await backfill.RunAsync(stoppingToken);
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(new RedactedException(exception), "The categorisation backfill failed; it will retry.");
                await Task.Delay(TimeSpan.FromSeconds(30), timeProvider, stoppingToken);
            }
        }
    }

    private async Task FollowSignalsAsync(CancellationToken stoppingToken)
    {
        await foreach (var (ownerUserId, trigger) in signal.Reader.ReadAllAsync(stoppingToken))
        {
            // The engine's own wake-ups replace a live run only on the poll's terms.
            Start(ownerUserId, trigger, fromSignal: trigger is not ("retry" or "resume"), stoppingToken);
        }
    }

    /// <summary>
    /// The wake-ups a finished run leaves: work recorded while an overdue run held the lease (FR-055),
    /// which nobody started by a new action, and the retry of a failed run (FR-064).
    /// </summary>
    public static IEnumerable<(string Trigger, TimeSpan Delay)> FollowUps(RunResult? result)
    {
        if (result?.WasOverdue == true)
        {
            yield return ("resume", TimeSpan.Zero);
        }

        if (result?.RetryAfter is { } delay)
        {
            yield return ("retry", delay);
        }
    }

    private async Task PollAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CategorisationSettings.PollInterval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PollOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(new RedactedException(exception), "The categorisation poll failed.");
            }
        }
    }

    private void Start(string ownerUserId, string trigger, bool fromSignal, CancellationToken cancellationToken)
    {
        var request = new RunRequest(ownerUserId, trigger, fromSignal);
        if (_gate.TryEnter(request))
        {
            Launch(request, cancellationToken);
        }
    }

    private void Launch(RunRequest request, CancellationToken cancellationToken)
    {
        var run = Task.Run(async () =>
        {
            RunResult? result;
            try
            {
                result = await RunAsync(request, cancellationToken);
            }
            finally
            {
                if (_gate.Exit(request.OwnerUserId) is { } next)
                {
                    Launch(next, cancellationToken);
                }
            }

            // Raised once the run's slot is free, so a retry's wait holds none.
            await RaiseFollowUpsAsync(request.OwnerUserId, result, cancellationToken);
        }, CancellationToken.None);
        _runs[run] = true;
        _ = run.ContinueWith(
            finished => _runs.TryRemove(finished, out _),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task<RunResult?> RunAsync(RunRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await runner.RunAsync(request.OwnerUserId, request.Trigger, request.FromSignal, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            // Starting a run failed; the work stays recorded for the next poll.
            logger.LogError(
                new RedactedException(exception),
                "A categorisation run for user {UserId} could not start.",
                request.OwnerUserId);
            return null;
        }
    }

    private async Task RaiseFollowUpsAsync(string ownerUserId, RunResult? result, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var (followUp, delay) in FollowUps(result))
            {
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, timeProvider, cancellationToken);
                }

                signal.Raise(ownerUserId, followUp);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}

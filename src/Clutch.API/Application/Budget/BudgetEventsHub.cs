using System.Diagnostics;
using System.Threading.Channels;
using Clutch.API.Application.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Budget;

/// <summary>
/// This instance's open Budget page streams (research R5). A run on this instance pushes at once;
/// while any stream is open one query a second finds revisions raised elsewhere.
/// </summary>
public sealed class BudgetEventsHub(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<BudgetEventsHub> logger) : IDisposable
{
    public const int MaximumStreamsPerUser = 5;

    private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, List<Subscription>> _streams = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _stopping = new();
    private bool _reading;
    private int _open;

    /// <summary>
    /// Open streams this instance accepts from all users together, so registering many accounts
    /// cannot exhaust its connections.
    /// </summary>
    public int MaximumStreams { get; init; } = 1000;

    /// <summary>Null when the user, or this instance, already has the most streams allowed.</summary>
    public Subscription? Subscribe(string ownerUserId)
    {
        lock (_gate)
        {
            _streams.TryGetValue(ownerUserId, out var open);
            if (_open >= MaximumStreams || open?.Count >= MaximumStreamsPerUser)
            {
                return null;
            }

            if (open is null)
            {
                _streams[ownerUserId] = open = [];
            }

            var subscription = new Subscription(this, ownerUserId);
            open.Add(subscription);
            _open++;
            CategorisationMetrics.StreamOpened(1);
            if (!_reading)
            {
                _reading = true;
                var stopping = _stopping.Token;
                _ = Task.Run(() => ReadAsync(stopping), CancellationToken.None);
            }

            return subscription;
        }
    }

    public void Publish(string ownerUserId, long revision)
    {
        lock (_gate)
        {
            if (_streams.TryGetValue(ownerUserId, out var open))
            {
                foreach (var subscription in open)
                {
                    subscription.Offer(revision);
                }
            }
        }
    }

    /// <summary>Ends every open stream of the user on this instance, such as when they sign out.</summary>
    public void EndAll(string ownerUserId)
    {
        List<Subscription> ending;
        lock (_gate)
        {
            if (!_streams.TryGetValue(ownerUserId, out var open))
            {
                return;
            }

            ending = [.. open];
        }

        foreach (var subscription in ending)
        {
            subscription.End();
        }
    }

    /// <summary>The user's current revision; 0 when they have none.</summary>
    public async Task<long> CurrentAsync(string ownerUserId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.CategorisationStates
            .Where(state => state.OwnerUserId == ownerUserId)
            .Select(state => state.ViewRevision)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private void Remove(Subscription subscription)
    {
        lock (_gate)
        {
            if (_streams.TryGetValue(subscription.OwnerUserId, out var open) && open.Remove(subscription))
            {
                _open--;
                CategorisationMetrics.StreamOpened(-1);
                if (open.Count == 0)
                {
                    _streams.Remove(subscription.OwnerUserId);
                }
            }
        }
    }

    private async Task ReadAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(ReadInterval, timeProvider, stopping);
                List<string> owners;
                lock (_gate)
                {
                    if (_streams.Count == 0)
                    {
                        _reading = false;
                        return;
                    }

                    owners = [.. _streams.Keys];
                }

                var started = Stopwatch.GetTimestamp();
                await using var scope = scopeFactory.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var revisions = await dbContext.CategorisationStates
                    .Where(state => owners.Contains(state.OwnerUserId))
                    .Select(state => new { state.OwnerUserId, state.ViewRevision })
                    .ToListAsync(stopping);
                CategorisationMetrics.RevisionRead(Stopwatch.GetElapsedTime(started));
                foreach (var item in revisions)
                {
                    Publish(item.OwnerUserId, item.ViewRevision);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(new RedactedException(exception), "The Budget page revisions could not be read.");
            }
        }
    }

    /// <summary>One open stream. Only the newest revision matters.</summary>
    public sealed class Subscription(BudgetEventsHub hub, string ownerUserId) : IDisposable
    {
        private readonly Channel<long> _revisions = Channel.CreateBounded<long>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        private readonly CancellationTokenSource _ended = new();
        private long _offered;

        public string OwnerUserId { get; } = ownerUserId;

        public ChannelReader<long> Revisions => _revisions.Reader;

        /// <summary>Cancelled when the stream must end, such as when its user signs out.</summary>
        public CancellationToken Ended => _ended.Token;

        public void End()
        {
            try
            {
                _ended.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The stream has already ended.
            }
        }

        public void Offer(long revision)
        {
            if (revision > _offered)
            {
                _offered = revision;
                _revisions.Writer.TryWrite(revision);
            }
        }

        public void Dispose()
        {
            hub.Remove(this);
            _ended.Dispose();
        }
    }
}

using System.Threading.Channels;

namespace Clutch.API.Infrastructure.Categorisation;

/// <summary>
/// The in-process wake-up a write path raises after it commits, so the instance that took the
/// change starts at once (research R4). Other instances find the work by polling.
/// </summary>
public sealed class CategorisationSignal
{
    private readonly Channel<(string OwnerUserId, string Trigger)> _channel =
        Channel.CreateUnbounded<(string OwnerUserId, string Trigger)>();

    public ChannelReader<(string OwnerUserId, string Trigger)> Reader => _channel.Reader;

    // trigger: a run trigger value of contracts/metrics.md.
    public void Raise(string ownerUserId, string trigger) => _channel.Writer.TryWrite((ownerUserId, trigger));
}

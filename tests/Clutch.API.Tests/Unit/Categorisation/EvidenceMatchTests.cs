using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class EvidenceMatchTests
{
    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid Fuel = Guid.NewGuid();

    private static (TransactionDirection, string?, LearningSignal) Signal(Guid id, Guid category, string key, string? merchant) =>
        (TransactionDirection.Outgoing, merchant,
            new LearningSignal(id, category, DateTimeOffset.UtcNow, new DateOnly(2026, 5, 1), key, 10m));

    [Fact]
    public void A_training_example_never_sees_its_own_signal()
    {
        var own = Guid.NewGuid();
        var other = Guid.NewGuid();
        var evidence = Evidence.FromSignals(
            [Signal(own, Gym, "SNAP FITNESS", null), Signal(other, Gym, "SNAP FITNESS", null)]);

        var match = evidence.Match(TransactionDirection.Outgoing, "SNAP FITNESS", null, exclude: own);

        Assert.Equal([other], match.Select(signal => signal.TransactionId).ToArray());
    }

    [Fact]
    public void The_match_holds_the_description_signals_and_the_nearest_merchant_set_with_signals()
    {
        var byDescription = Guid.NewGuid();
        var byMerchant = Guid.NewGuid();
        var evidence = Evidence.FromSignals(
        [
            Signal(byDescription, Gym, "COLES ALTONA", "COLES"),
            Signal(byMerchant, Fuel, "COLES NEWPORT", "COLES"),
            Signal(Guid.NewGuid(), Fuel, "AMPOL LARA", "AMPOL"),
        ]);

        var match = evidence.Match(TransactionDirection.Outgoing, "COLES ALTONA", "COLES");

        Assert.Equal(
            new[] { byDescription, byMerchant }.Order(),
            match.Select(signal => signal.TransactionId).Order());
    }

    [Fact]
    public void Another_direction_is_not_matched() =>
        Assert.Empty(Evidence.FromSignals([Signal(Guid.NewGuid(), Gym, "REFUND", null)])
            .Match(TransactionDirection.Incoming, "REFUND", null));
}

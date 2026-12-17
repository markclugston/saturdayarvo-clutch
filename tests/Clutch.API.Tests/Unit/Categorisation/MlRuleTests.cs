using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class MlActivationTests
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    [Fact]
    public void Nineteen_signals_are_too_few() =>
        Assert.False(MlActivation.Evaluate([.. Outgoing(First, 14), .. Outgoing(Second, 5)]).IsActive);

    [Fact]
    public void One_category_with_five_is_too_few() =>
        Assert.False(MlActivation.Evaluate([.. Outgoing(First, 16), .. Outgoing(Second, 4)]).IsActive);

    [Fact]
    public void Twenty_signals_and_two_categories_of_five_activate()
    {
        var result = MlActivation.Evaluate([.. Outgoing(First, 15), .. Outgoing(Second, 5)]);

        Assert.True(result.IsActive);
        Assert.True(result.For(TransactionDirection.Outgoing).SetEquals([First, Second]));
        Assert.Empty(result.For(TransactionDirection.Incoming));
    }

    [Fact]
    public void Only_eligible_categories_are_predicted_without_renormalising()
    {
        var probabilities = new Dictionary<Guid, double> { [First] = 0.6, [Second] = 0.4 };

        var prediction = MlActivation.Predict(probabilities, new HashSet<Guid> { Second });

        Assert.Equal(Second, prediction!.Value.CategoryId);
        Assert.Equal(0.4, prediction.Value.Probability);
        Assert.Null(MlActivation.Predict(probabilities, new HashSet<Guid>()));
    }

    private static IEnumerable<(TransactionDirection, Guid)> Outgoing(Guid category, int count) =>
        Enumerable.Repeat((TransactionDirection.Outgoing, category), count);
}

public sealed class ThresholdCalibrationTests
{
    [Fact]
    public void The_lowest_threshold_reaching_the_target_is_chosen()
    {
        CrossCheckedPrediction[] predictions =
        [
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.95, true), 30),
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.915, false), 5),
        ];

        Assert.Equal(new Calibration(0.92m, 1m), ThresholdCalibration.Calibrate(predictions));
    }

    [Fact]
    public void Fewer_than_twenty_predictions_are_not_enough() =>
        Assert.Null(ThresholdCalibration.Calibrate(
            [.. Enumerable.Repeat(new CrossCheckedPrediction(0.99, true), 19)]));

    [Fact]
    public void Precision_below_the_target_gives_no_threshold() =>
        Assert.Null(ThresholdCalibration.Calibrate(
        [
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.995, true), 90),
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.995, false), 10),
        ]));
}

public sealed class MlRetentionTests
{
    private static readonly Guid Held = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();
    private static readonly HashSet<Guid> Both = [Held, Other];

    [Fact]
    public void A_held_category_is_kept_from_seventy_percent() => Assert.Equal(Held, Decide(Held, 0.70, 0.30, Both));

    [Fact]
    public void Another_category_at_the_threshold_replaces_it() =>
        Assert.Equal(Other, Decide(Held, 0.05, 0.95, Both));

    [Fact]
    public void Otherwise_it_returns_to_unallocated() => Assert.Null(Decide(Held, 0.69, 0.31, Both));

    [Fact]
    public void An_ineligible_category_is_not_kept() => Assert.Null(Decide(Held, 0.99, 0.01, [Other]));

    [Fact]
    public void An_unallocated_row_needs_the_apply_threshold()
    {
        Assert.Null(Decide(null, 0.89, 0.11, Both));
        Assert.Equal(Held, Decide(null, 0.90, 0.10, Both));
    }

    private static Guid? Decide(Guid? current, double held, double other, HashSet<Guid> eligible) =>
        MlRetention.Decide(
            current, new Dictionary<Guid, double> { [Held] = held, [Other] = other }, eligible, 0.90);
}

public sealed class TrainingWeightTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(24, 0.5)]
    [InlineData(48, 0.25)]
    [InlineData(120, 0.25)]
    public void Weight_halves_every_two_years_with_a_floor(int monthsOld, double weight) =>
        Assert.Equal(weight, TrainingWeight.For(Today.AddMonths(-monthsOld), Today), 2);

    [Fact]
    public void A_future_date_weighs_one() => Assert.Equal(1f, TrainingWeight.For(Today.AddDays(3), Today));
}

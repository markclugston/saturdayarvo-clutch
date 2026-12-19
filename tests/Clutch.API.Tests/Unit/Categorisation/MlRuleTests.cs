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
    // 078 FR-015: the threshold is always 0.90; precision is measured and recorded, never a gate.
    [Theory]
    [InlineData(30, 5, 0.8571)]
    [InlineData(19, 0, 1.0)]
    [InlineData(90, 10, 0.9)]
    public void The_threshold_is_always_90_and_the_precision_at_it_is_recorded(int right, int wrong, double precision)
    {
        CrossCheckedPrediction[] predictions =
        [
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.95, true), right),
            .. Enumerable.Repeat(new CrossCheckedPrediction(0.915, false), wrong),
            new CrossCheckedPrediction(0.89, false),
        ];

        Assert.Equal(new Calibration(0.90m, (decimal)precision), ThresholdCalibration.Calibrate(predictions));
    }

    [Fact]
    public void With_nothing_at_the_threshold_the_recorded_precision_is_nought() =>
        Assert.Equal(
            new Calibration(0.90m, 0m),
            ThresholdCalibration.Calibrate([new CrossCheckedPrediction(0.5, true)]));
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

public sealed class MlHistoryRuleTests
{
    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid Fuel = Guid.NewGuid();

    [Fact]
    public void The_activation_minimums_are_the_074_values()
    {
        Assert.Equal(20, CategorisationSettings.MlMinimumSignals);
        Assert.Equal(2, CategorisationSettings.MlMinimumCategories);
        Assert.Equal(5, CategorisationSettings.MlCategoryMinimumSignals);
    }

    [Fact]
    public void An_example_names_the_categories_of_its_own_history()
    {
        var features = new Clutch.API.Application.Categorisation.CategoryFeatures(
            "SHOP", null, TransactionDirection.Outgoing, Guid.NewGuid(), 10m, new DateOnly(2026, 3, 1),
            [
                new LearningSignal(Guid.NewGuid(), Gym, DateTimeOffset.UtcNow, new DateOnly(2026, 1, 1), "SHOP", 10m),
                new LearningSignal(Guid.NewGuid(), Gym, DateTimeOffset.UtcNow, new DateOnly(2026, 2, 1), "SHOP", 10m),
            ]);

        var categories = Clutch.API.Application.Categorisation.ModelTrainer.MatchCategories(
            new Clutch.API.Application.Categorisation.TrainingExample(features, Fuel, 1f));

        Assert.Equal([Gym], categories.ToArray());
    }

    // FR-012: calibration weights a held-out prediction as scoring weights it.
    [Fact]
    public void Calibration_applies_the_match_weighting()
    {
        var examples = Enumerable.Range(0, 60).Select(index =>
        {
            var (name, category) = index % 2 == 0 ? ("GYM", Gym) : ("FUEL", Fuel);
            return new Clutch.API.Application.Categorisation.TrainingExample(
                new Clutch.API.Application.Categorisation.CategoryFeatures(
                    name, null, TransactionDirection.Outgoing, Guid.NewGuid(), 10m + index, new DateOnly(2026, 3, 1),
                    [new LearningSignal(Guid.NewGuid(), category, DateTimeOffset.UtcNow, new DateOnly(2026, 2, 1), name, 10m)]),
                category,
                1f);
        }).ToList();
        var eligibility = MlActivation.Evaluate(
            [.. examples.Select(example => (TransactionDirection.Outgoing, example.CategoryId))]);
        var unweighted = examples
            .Select(example => example with { Features = example.Features with { History = [] } })
            .ToList();

        // Raw 0.85 is below the threshold of 0.90; weighted with its match it is 0.919.
        Assert.Equal(1m, Clutch.API.Application.Categorisation.ModelTrainer.Train(
            new ByName(), examples, eligibility, CancellationToken.None).Calibration.Precision);
        Assert.Equal(0m, Clutch.API.Application.Categorisation.ModelTrainer.Train(
            new ByName(), unweighted, eligibility, CancellationToken.None).Calibration.Precision);
    }

    // Gives a description's own category 0.85 and the other 0.15.
    private sealed class ByName : Clutch.API.Application.Categorisation.ICategoryClassifier
    {
        public int FormatVersion => 1;

        public byte[] Train(
            IReadOnlyList<Clutch.API.Application.Categorisation.TrainingExample> examples,
            CancellationToken cancellationToken) => [];

        public Clutch.API.Application.Categorisation.ICategoryModel Load(byte[] model) => new Model();

        private sealed class Model : Clutch.API.Application.Categorisation.ICategoryModel
        {
            public IReadOnlyList<IReadOnlyDictionary<Guid, double>> Score(
                IReadOnlyList<Clutch.API.Application.Categorisation.CategoryFeatures> features) =>
                [.. features.Select(feature => (IReadOnlyDictionary<Guid, double>)new Dictionary<Guid, double>
                {
                    [Gym] = feature.DescriptionKey == "GYM" ? 0.85 : 0.15,
                    [Fuel] = feature.DescriptionKey == "FUEL" ? 0.85 : 0.15,
                })];
        }
    }

    [Fact]
    public void An_example_without_history_names_no_category()
    {
        var features = new Clutch.API.Application.Categorisation.CategoryFeatures(
            "SHOP", null, TransactionDirection.Outgoing, Guid.NewGuid(), 10m);

        Assert.Empty(Clutch.API.Application.Categorisation.ModelTrainer.MatchCategories(
            new Clutch.API.Application.Categorisation.TrainingExample(features, Fuel, 1f)));
    }
}

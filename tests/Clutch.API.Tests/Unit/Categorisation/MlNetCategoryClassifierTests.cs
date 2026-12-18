using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class MlNetCategoryClassifierTests
{
    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid Fuel = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private readonly MlNetCategoryClassifier _classifier = new();

    [Fact]
    public void Predicts_the_category_of_similar_descriptions()
    {
        var model = _classifier.Load(_classifier.Train(Examples(), CancellationToken.None));

        var scores = model.Score([Features("ANYTIME FITNESS NEWPORT", 20m), Features("AMPOL FUEL LARA", 80m)]);

        Assert.True(scores[0][Gym] > scores[0][Fuel]);
        Assert.True(scores[1][Fuel] > scores[1][Gym]);
        Assert.All(scores, item => Assert.Equal(1d, item.Values.Sum(), 3));
    }

    [Fact]
    public void The_same_examples_give_the_same_probabilities()
    {
        CategoryFeatures[] features = [Features("ANYTIME FITNESS NEWPORT", 20m)];

        var first = _classifier.Load(_classifier.Train(Examples(), CancellationToken.None)).Score(features);
        var second = _classifier.Load(_classifier.Train(Examples(), CancellationToken.None)).Score(features);

        Assert.Equal(first[0][Gym], second[0][Gym], 6);
    }

    [Fact]
    public void Heavier_examples_count_for_more()
    {
        TrainingExample[] examples =
        [
            .. Enumerable.Repeat(new TrainingExample(Features("CORNER STORE", 10m), Gym, 1f), 6),
            .. Enumerable.Repeat(new TrainingExample(Features("CORNER STORE", 10m), Fuel, 0.25f), 6),
        ];

        var scores = _classifier.Load(_classifier.Train(examples, CancellationToken.None))
            .Score([Features("CORNER STORE", 10m)]);

        Assert.True(scores[0][Gym] > scores[0][Fuel]);
    }

    [Fact]
    public void Bytes_that_are_not_a_model_do_not_load() =>
        Assert.ThrowsAny<Exception>(() => _classifier.Load([1, 2, 3]));

    [Fact]
    public void Format_version_follows_the_merchant_rules() =>
        Assert.Equal(MerchantRules.Current.Version, _classifier.FormatVersion % 10_000);

    private static TrainingExample[] Examples() =>
    [
        .. new[] { "ALTONA", "WERRIBEE", "LARA", "COBURG", "EPPING", "MELTON", "SUNBURY", "KEW" }
            .SelectMany(place => new[]
            {
                new TrainingExample(Features($"ANYTIME FITNESS {place}", 20m), Gym, 1f),
                new TrainingExample(Features($"AMPOL FUEL {place}", 85m), Fuel, 1f),
            }),
    ];

    [Fact]
    public void Feature_version_is_two() =>
        Assert.Equal(2, _classifier.FormatVersion / 10_000);

    [Fact]
    public void The_day_of_the_month_separates_a_repeated_description()
    {
        // The same name and amount, told apart only by the day (FR-010).
        TrainingExample[] examples =
        [
            .. Enumerable.Range(0, 24).Select(index => new TrainingExample(
                Dated("CORNER STORE", new DateOnly(2026, 1 + (index % 12), 2)), Gym, 1f)),
            .. Enumerable.Range(0, 24).Select(index => new TrainingExample(
                Dated("CORNER STORE", new DateOnly(2026, 1 + (index % 12), 27)), Fuel, 1f)),
        ];
        var model = _classifier.Load(_classifier.Train(examples, CancellationToken.None));

        var scores = model.Score([Dated("CORNER STORE", new DateOnly(2026, 6, 2)), Dated("CORNER STORE", new DateOnly(2026, 6, 27))]);

        Assert.True(scores[0][Gym] > scores[0][Fuel]);
        Assert.True(scores[1][Fuel] > scores[1][Gym]);
    }

    [Fact]
    public void The_categories_of_the_match_history_inform_the_score()
    {
        TrainingExample[] examples =
        [
            .. Enumerable.Range(0, 20).Select(index => new TrainingExample(
                WithHistory("SHOP", 20m + index, Gym), Gym, 1f)),
            .. Enumerable.Range(0, 20).Select(index => new TrainingExample(
                WithHistory("SHOP", 20m + index, Fuel), Fuel, 1f)),
        ];
        var model = _classifier.Load(_classifier.Train(examples, CancellationToken.None));

        var scores = model.Score([WithHistory("SHOP", 25m, Gym), WithHistory("SHOP", 25m, Fuel)]);

        Assert.True(scores[0][Gym] > scores[0][Fuel]);
        Assert.True(scores[1][Fuel] > scores[1][Gym]);
    }

    [Fact]
    public void A_row_with_no_match_history_and_no_date_still_scores()
    {
        var model = _classifier.Load(_classifier.Train(Examples(), CancellationToken.None));

        var scores = model.Score([Features("ANYTIME FITNESS KEW", 20m) with { History = [] }]);

        Assert.Equal(1d, scores[0].Values.Sum(), 3);
    }

    private static CategoryFeatures Dated(string description, DateOnly date) =>
        Features(description, 10m) with { TransactionDate = date };

    private static CategoryFeatures WithHistory(string description, decimal amount, Guid category) =>
        Features(description, amount) with
        {
            TransactionDate = new DateOnly(2026, 3, 10),
            History = [new LearningSignal(Guid.NewGuid(), category, DateTimeOffset.UtcNow, new DateOnly(2026, 2, 10), description, amount)],
        };

    private static CategoryFeatures Features(string description, decimal amount) =>
        new(description, MerchantKey.For(description), TransactionDirection.Outgoing, Account, amount);
}

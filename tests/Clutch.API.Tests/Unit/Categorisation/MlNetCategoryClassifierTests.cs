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

    private static CategoryFeatures Features(string description, decimal amount) =>
        new(description, MerchantKey.For(description), TransactionDirection.Outgoing, Account, amount);
}

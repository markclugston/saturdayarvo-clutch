using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Categorisation;

public sealed class ModelTrainerTests
{
    private static readonly Guid Gym = Guid.NewGuid();
    private static readonly Guid Fuel = Guid.NewGuid();

    // 078 FR-010: exact matches teach the model but are never scored, and never teach the model
    // that scores their own description and direction.
    [Fact]
    public void Precision_scores_manual_examples_without_their_exact_copies()
    {
        var manual = Enumerable.Range(0, 30)
            .Select(index => Example($"SHOP {index:00}", index % 2 == 0 ? Gym : Fuel, exactMatch: false))
            .ToList();
        var copies = manual.SelectMany(example => Enumerable.Repeat(example with { IsExactMatch = true }, 4)).ToList();
        var classifier = new Recording();
        var eligibility = MlActivation.Evaluate(
            [.. manual.Select(example => (TransactionDirection.Outgoing, example.CategoryId))]);

        var trained = ModelTrainer.Train(classifier, [.. manual, .. copies], eligibility, CancellationToken.None);

        Assert.Equal(30, classifier.Scored.Sum(fold => fold.Count));
        Assert.All(classifier.Scored.Zip(classifier.Trained), fold =>
        {
            var held = fold.First.Select(features => features.DescriptionKey).ToHashSet();
            Assert.DoesNotContain(fold.Second, example => held.Contains(example.Features.DescriptionKey));
            // Every other description's manual example and its four copies.
            Assert.Equal((30 - held.Count) * 5, fold.Second.Count);
        });
        Assert.Equal(150, classifier.Trained[^1].Count);
        Assert.Equal(1m, trained.Calibration.Precision);
    }

    private static TrainingExample Example(string description, Guid category, bool exactMatch) => new(
        new CategoryFeatures(description, null, TransactionDirection.Outgoing, Guid.Empty, 10m),
        category,
        1f,
        exactMatch);

    // Records what each model was trained on and scored; names Gym for even shops, Fuel for odd.
    private sealed class Recording : ICategoryClassifier
    {
        public List<IReadOnlyList<TrainingExample>> Trained { get; } = [];

        public List<IReadOnlyList<CategoryFeatures>> Scored { get; } = [];

        public int FormatVersion => 1;

        public byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken)
        {
            Trained.Add([.. examples]);
            return [];
        }

        public ICategoryModel Load(byte[] model) => new Model(this);

        private sealed class Model(Recording owner) : ICategoryModel
        {
            public IReadOnlyList<IReadOnlyDictionary<Guid, double>> Score(IReadOnlyList<CategoryFeatures> features)
            {
                owner.Scored.Add([.. features]);
                return [.. features.Select(feature =>
                {
                    var gym = int.Parse(feature.DescriptionKey[^2..], System.Globalization.CultureInfo.InvariantCulture) % 2 == 0;
                    return (IReadOnlyDictionary<Guid, double>)new Dictionary<Guid, double>
                    {
                        [Gym] = gym ? 0.99 : 0.01,
                        [Fuel] = gym ? 0.01 : 0.99,
                    };
                })];
            }
        }
    }
}

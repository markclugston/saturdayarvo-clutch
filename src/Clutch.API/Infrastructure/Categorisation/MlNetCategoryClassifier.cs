using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;
using Microsoft.ML.Transforms.Text;

namespace Clutch.API.Infrastructure.Categorisation;

/// <summary>
/// A multiclass LbfgsMaximumEntropy model (FR-031) over word and character n-grams of the
/// description, the merchant, direction, account and amount band (FR-032). Training is
/// single-threaded and seeded, so the same examples give the same model.
/// </summary>
public sealed class MlNetCategoryClassifier : ICategoryClassifier
{
    private const int FeatureVersion = 2;
    private const float L2Regularisation = 0.01f;

    public int FormatVersion => (FeatureVersion * 10_000) + MerchantRules.Current.Version;

    public byte[] Train(IReadOnlyList<TrainingExample> examples, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ml = new MLContext(seed: 1);
        var data = ml.Data.LoadFromEnumerable(examples.Select(example => new Input
        {
            Label = example.CategoryId.ToString("N"),
            Tokens = Tokens(example.Features),
            Weight = example.Weight,
        }));
        var pipeline = ml.Transforms.Conversion.MapValueToKey("LabelKey", nameof(Input.Label))
            .Append(ml.Transforms.Conversion.MapValueToKey("TokenKeys", nameof(Input.Tokens)))
            .Append(ml.Transforms.Text.ProduceNgrams(
                "Features",
                "TokenKeys",
                ngramLength: 1,
                useAllLengths: false,
                weighting: NgramExtractingEstimator.WeightingCriteria.Tf))
            .Append(ml.Transforms.NormalizeLpNorm("Features"))
            .Append(ml.MulticlassClassification.Trainers.LbfgsMaximumEntropy(
                new LbfgsMaximumEntropyMulticlassTrainer.Options
                {
                    LabelColumnName = "LabelKey",
                    FeatureColumnName = "Features",
                    ExampleWeightColumnName = nameof(Input.Weight),
                    L1Regularization = 0f,
                    L2Regularization = L2Regularisation,
                    NumberOfThreads = 1,
                }));
        var model = pipeline.Fit(data);
        using var stream = new MemoryStream();
        ml.Model.Save(model, data.Schema, stream);
        return stream.ToArray();
    }

    public ICategoryModel Load(byte[] model)
    {
        var ml = new MLContext(seed: 1);
        using var stream = new MemoryStream(model);
        return new Model(ml, ml.Model.Load(stream, out _));
    }

    // Each feature is a prefixed token, so one bag holds the text and the categorical features.
    private static string[] Tokens(CategoryFeatures features)
    {
        var tokens = new List<string>();
        var words = features.DescriptionKey.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < words.Length; index++)
        {
            tokens.Add($"w:{words[index]}");
            if (index + 1 < words.Length)
            {
                tokens.Add($"b:{words[index]} {words[index + 1]}");
            }
        }

        var text = features.DescriptionKey;
        for (var length = 3; length <= 5; length++)
        {
            for (var start = 0; start + length <= text.Length; start++)
            {
                tokens.Add($"c:{text.Substring(start, length)}");
            }
        }

        if (features.MerchantKey is { } merchant)
        {
            tokens.Add($"m:{merchant}");
        }

        tokens.Add($"d:{features.Direction}");
        tokens.Add($"a:{features.AccountId:N}");
        tokens.Add($"v:{(features.Amount < 1 ? 0 : (int)Math.Log2((double)features.Amount) + 1)}");
        AddDateTokens(tokens, features);
        AddHistoryTokens(tokens, features);
        return [.. tokens];
    }

    // Date patterns (075 FR-010): day of the month, part of the month, day of the week, month of the year.
    private static void AddDateTokens(List<string> tokens, CategoryFeatures features)
    {
        if (features.TransactionDate is not { } date)
        {
            return;
        }

        tokens.Add($"dm:{date.Day}");
        tokens.Add($"dp:{(date.Day <= 10 ? 1 : date.Day <= 20 ? 2 : 3)}");
        tokens.Add($"dw:{(int)date.DayOfWeek}");
        tokens.Add($"mo:{date.Month}");
    }

    // Which categories the match went to, and how close its dates and amounts are (FR-010).
    private static void AddHistoryTokens(List<string> tokens, CategoryFeatures features)
    {
        if (features.History is not { Count: > 0 } history)
        {
            return;
        }

        foreach (var signal in history)
        {
            var category = signal.CategoryId.ToString("N");
            tokens.Add($"h:{category}");
            var larger = Math.Max(features.Amount, signal.Amount);
            if (larger > 0 && Math.Abs(features.Amount - signal.Amount) <= larger * 0.10m)
            {
                tokens.Add($"ha:{category}");
            }

            if (features.TransactionDate is { } date
                && Math.Abs(date.Day - signal.TransactionDate.Day) <= 3)
            {
                tokens.Add($"hd:{category}");
            }
        }
    }

    private sealed class Input
    {
        public string Label { get; set; } = string.Empty;

        public string[] Tokens { get; set; } = [];

        public float Weight { get; set; }
    }

    private sealed class Model(MLContext ml, ITransformer transformer) : ICategoryModel
    {
        public IReadOnlyList<IReadOnlyDictionary<Guid, double>> Score(IReadOnlyList<CategoryFeatures> features)
        {
            var data = ml.Data.LoadFromEnumerable(features.Select(item => new Input
            {
                Tokens = Tokens(item),
                Weight = 1,
            }));
            var scored = transformer.Transform(data);
            VBuffer<ReadOnlyMemory<char>> names = default;
            scored.Schema["Score"].GetSlotNames(ref names);
            var categories = names.DenseValues().Select(name => Guid.ParseExact(name.ToString(), "N")).ToArray();
            var results = new List<IReadOnlyDictionary<Guid, double>>(features.Count);
            foreach (var scores in scored.GetColumn<float[]>("Score"))
            {
                results.Add(categories
                    .Select((category, index) => (category, probability: (double)scores[index]))
                    .ToDictionary(item => item.category, item => item.probability));
            }

            return results;
        }
    }
}

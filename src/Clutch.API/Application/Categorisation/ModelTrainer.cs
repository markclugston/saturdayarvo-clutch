using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Application.Categorisation;

/// <summary>A model that passed calibration, or nothing when none did (FR-033).</summary>
public sealed record TrainedModel(byte[] Model, Calibration Calibration);

public static class ModelTrainer
{
    /// <summary>
    /// Trains on every learning signal and calibrates the apply threshold by 5-fold
    /// cross-checking, applying the same eligibility rule that scoring applies (research R6).
    /// </summary>
    public static TrainedModel? Train(
        ICategoryClassifier classifier,
        IReadOnlyList<TrainingExample> examples,
        MlEligibility eligibility,
        CancellationToken cancellationToken,
        Action<int>? stepDone = null)
    {
        // Spreads each category across the folds, the same way every time.
        var ordered = examples
            .OrderBy(example => example.CategoryId)
            .ThenBy(example => example.Features.DescriptionKey, StringComparer.Ordinal)
            .ThenBy(example => example.Features.Amount)
            .ToList();
        var predictions = new List<CrossCheckedPrediction>(ordered.Count);
        for (var fold = 0; fold < CategorisationSettings.MlCrossCheckFolds; fold++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stepDone?.Invoke(fold);
            var held = ordered.Where((_, index) => index % CategorisationSettings.MlCrossCheckFolds == fold).ToList();
            var training = ordered.Where((_, index) => index % CategorisationSettings.MlCrossCheckFolds != fold).ToList();
            if (held.Count == 0 || training.Select(example => example.CategoryId).Distinct().Count() < 2)
            {
                continue;
            }

            var model = classifier.Load(classifier.Train(training, cancellationToken));
            var scores = model.Score([.. held.Select(example => example.Features)]);
            for (var index = 0; index < held.Count; index++)
            {
                var example = held[index];
                // Weighted as scoring weights it, so the calibrated threshold means the same thing (FR-012).
                var eligible = eligibility.For(example.Features.Direction);
                var weighted = MatchWeighting.Apply(scores[index], MatchCategories(example), eligible);
                if (MlActivation.Predict(weighted, eligible) is { } prediction)
                {
                    predictions.Add(new CrossCheckedPrediction(
                        prediction.Probability, prediction.CategoryId == example.CategoryId));
                }
            }
        }

        stepDone?.Invoke(CategorisationSettings.MlCrossCheckFolds);
        var trained = ThresholdCalibration.Calibrate(predictions) is { } calibration
            ? new TrainedModel(classifier.Train(ordered, cancellationToken), calibration)
            : null;
        stepDone?.Invoke(CategorisationSettings.RelearnTrainingSteps);
        return trained;
    }

    /// <summary>The categories the example's match went to, never counting its own signal (FR-012).</summary>
    public static IReadOnlySet<Guid> MatchCategories(TrainingExample example) =>
        example.Features.History is { } history
            ? history.Select(signal => signal.CategoryId).ToHashSet()
            : new HashSet<Guid>();
}

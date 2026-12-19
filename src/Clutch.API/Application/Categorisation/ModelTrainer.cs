using Clutch.API.Domain.Categorisation;

namespace Clutch.API.Application.Categorisation;

/// <summary>A model and the precision it was measured at.</summary>
public sealed record TrainedModel(byte[] Model, Calibration Calibration);

public static class ModelTrainer
{
    /// <summary>
    /// Trains on every example and measures precision by 5-fold cross-checking, applying the same
    /// eligibility rule that scoring applies (research R6). Only manual decisions are scored, and a
    /// fold never learns from the exact matches of a description it scores (078 FR-010).
    /// </summary>
    public static TrainedModel Train(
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
        var manual = ordered.Where(example => !example.IsExactMatch).ToList();
        var exact = ordered.Where(example => example.IsExactMatch).ToList();
        var predictions = new List<CrossCheckedPrediction>(manual.Count);
        for (var fold = 0; fold < CategorisationSettings.MlCrossCheckFolds; fold++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stepDone?.Invoke(fold);
            var held = manual.Where((_, index) => index % CategorisationSettings.MlCrossCheckFolds == fold).ToList();
            var heldDescriptions = held
                .Select(example => (example.Features.DescriptionKey, example.Features.Direction))
                .ToHashSet();
            List<TrainingExample> training =
            [
                .. manual.Where((_, index) => index % CategorisationSettings.MlCrossCheckFolds != fold),
                .. exact.Where(example => !heldDescriptions.Contains(
                    (example.Features.DescriptionKey, example.Features.Direction))),
            ];
            if (held.Count == 0 || training.Select(example => example.CategoryId).Distinct().Count() < 2)
            {
                continue;
            }

            var model = classifier.Load(classifier.Train(training, cancellationToken));
            var scores = model.Score([.. held.Select(example => example.Features)]);
            for (var index = 0; index < held.Count; index++)
            {
                var example = held[index];
                // Weighted as scoring weights it, so the measured precision describes it (FR-012).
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
        var trained = new TrainedModel(
            classifier.Train(ordered, cancellationToken), ThresholdCalibration.Calibrate(predictions));
        stepDone?.Invoke(CategorisationSettings.RelearnTrainingSteps);
        return trained;
    }

    /// <summary>The categories the example's match went to, never counting its own signal (FR-012).</summary>
    public static IReadOnlySet<Guid> MatchCategories(TrainingExample example) =>
        example.Features.History is { } history
            ? history.Select(signal => signal.CategoryId).ToHashSet()
            : new HashSet<Guid>();
}

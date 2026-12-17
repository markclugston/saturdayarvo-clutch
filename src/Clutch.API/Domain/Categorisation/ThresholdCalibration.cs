namespace Clutch.API.Domain.Categorisation;

/// <summary>A cross-checked prediction and whether it named the user's category.</summary>
public sealed record CrossCheckedPrediction(double Probability, bool Correct);

public sealed record Calibration(decimal Threshold, decimal Precision);

public static class ThresholdCalibration
{
    /// <summary>
    /// The lowest threshold from 0.90 to 0.99 reaching the target precision over enough
    /// predictions; null when none does, and the model categorises nothing (FR-033).
    /// </summary>
    public static Calibration? Calibrate(IReadOnlyCollection<CrossCheckedPrediction> predictions)
    {
        for (var percent = CategorisationSettings.MlLowestThresholdPercent;
             percent <= CategorisationSettings.MlHighestThresholdPercent;
             percent++)
        {
            var threshold = percent / 100d;
            var total = predictions.Count(prediction => prediction.Probability >= threshold);
            var correct = predictions.Count(prediction => prediction.Probability >= threshold && prediction.Correct);
            if (total >= CategorisationSettings.MlMinimumPredictions
                && correct >= CategorisationSettings.MlTargetPrecision * total)
            {
                return new Calibration(percent / 100m, Math.Round((decimal)correct / total, 4, MidpointRounding.ToZero));
            }
        }

        return null;
    }
}

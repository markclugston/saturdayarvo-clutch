namespace Clutch.API.Domain.Categorisation;

/// <summary>A cross-checked prediction and whether it named the user's category.</summary>
public sealed record CrossCheckedPrediction(double Probability, bool Correct);

public sealed record Calibration(decimal Threshold, decimal Precision);

public static class ThresholdCalibration
{
    /// <summary>
    /// The threshold is always 0.90 (078 FR-015); the precision the cross-checked predictions reach
    /// there is recorded, never a gate.
    /// </summary>
    public static Calibration Calibrate(IReadOnlyCollection<CrossCheckedPrediction> predictions)
    {
        var threshold = (double)CategorisationSettings.MlApplyThreshold;
        var total = predictions.Count(prediction => prediction.Probability >= threshold);
        var correct = predictions.Count(prediction => prediction.Probability >= threshold && prediction.Correct);
        return new Calibration(
            CategorisationSettings.MlApplyThreshold,
            total == 0 ? 0m : Math.Round((decimal)correct / total, 4, MidpointRounding.ToZero));
    }
}

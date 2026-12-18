using Clutch.API.Domain.Transactions;

namespace Clutch.API.Domain.Categorisation;

public static class Confidence
{
    /// <summary>The stored value: 4 decimal places, never rounded up past what was measured.</summary>
    public static decimal Stored(double probability) =>
        Math.Round((decimal)Math.Clamp(probability, 0d, 1d), 4, MidpointRounding.ToZero);

    /// <summary>The percentage shown: rounded down, and never 100 for a model (FR-021).</summary>
    public static int Percent(decimal confidence, AutomaticStage stage)
    {
        if (stage != AutomaticStage.Ml)
        {
            return 100;
        }

        return Math.Min(99, (int)Math.Floor(confidence * 100m));
    }
}

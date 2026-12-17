namespace Clutch.API.Domain.Categorisation;

public static class TrainingWeight
{
    private const double DaysPerMonth = 30.4375;

    /// <summary>Halves every 24 months of transaction age, never below 0.25 (FR-037).</summary>
    public static float For(DateOnly transactionDate, DateOnly today)
    {
        var months = Math.Max(0, today.DayNumber - transactionDate.DayNumber) / DaysPerMonth;
        return (float)Math.Max(
            CategorisationSettings.MinimumTrainingWeight,
            Math.Pow(0.5, months / CategorisationSettings.HalfLifeMonths));
    }
}

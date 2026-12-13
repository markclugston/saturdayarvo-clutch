using System.Globalization;

namespace Clutch.API.Domain.Shared;

// Every amount is a dollar amount with at most two decimal places (072 FR-004).
public static class AmountPrecision
{
    public const int DecimalPlaces = 2;
    public const string Message = "Enter at most 2 decimal places";

    public static bool IsValid(decimal amount) => decimal.Round(amount, DecimalPlaces) == amount;

    public static string Format(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);
}

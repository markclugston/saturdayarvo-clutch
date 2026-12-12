using System.Globalization;

namespace Clutch.API.Domain.Budget;

/// <summary>A calendar month, written <c>yyyy-MM</c>.</summary>
public readonly record struct BudgetMonth(int Year, int Month)
{
    public const string Format = "yyyy-MM";

    public DateOnly FirstDay => new(Year, Month, 1);

    public DateOnly LastDay => new(Year, Month, DateTime.DaysInMonth(Year, Month));

    public static bool TryParse(string? text, out BudgetMonth month)
    {
        month = default;
        if (text is not { Length: 7 }
            || text[4] != '-'
            || !text.Where((character, index) => index != 4).All(char.IsAsciiDigit)
            || !int.TryParse(text.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(text.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || year is < 1 or > 9999
            || number is < 1 or > 12)
        {
            return false;
        }

        month = new BudgetMonth(year, number);
        return true;
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Year:D4}-{Month:D2}");
}

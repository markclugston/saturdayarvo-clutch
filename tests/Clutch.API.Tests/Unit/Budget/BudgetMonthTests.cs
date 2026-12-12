using Clutch.API.Domain.Budget;

namespace Clutch.API.Tests.Unit.Budget;

public sealed class BudgetMonthTests
{
    [Theory]
    [InlineData("2026-11", 2026, 11)]
    [InlineData("0001-01", 1, 1)]
    [InlineData("9999-12", 9999, 12)]
    public void Parses_year_and_month_text(string text, int year, int month)
    {
        Assert.True(BudgetMonth.TryParse(text, out var parsed));
        Assert.Equal(year, parsed.Year);
        Assert.Equal(month, parsed.Month);
        Assert.Equal(text, parsed.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-1")]
    [InlineData("2026-13")]
    [InlineData("2026-00")]
    [InlineData("2026-11-01")]
    [InlineData("26-11")]
    [InlineData(" 2026-11")]
    [InlineData("2026/11")]
    [InlineData("abcd-ef")]
    [InlineData("0000-01")]
    public void Rejects_anything_but_yyyy_mm(string? text) =>
        Assert.False(BudgetMonth.TryParse(text, out _));

    [Theory]
    [InlineData(2026, 11, "2026-11-01", "2026-11-30")]
    [InlineData(2024, 2, "2024-02-01", "2024-02-29")]
    [InlineData(2026, 2, "2026-02-01", "2026-02-28")]
    [InlineData(9999, 12, "9999-12-01", "9999-12-31")]
    public void Covers_first_to_last_day(int year, int month, string first, string last)
    {
        var parsed = new BudgetMonth(year, month);
        Assert.Equal(DateOnly.Parse(first), parsed.FirstDay);
        Assert.Equal(DateOnly.Parse(last), parsed.LastDay);
    }
}

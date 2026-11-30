using System.Globalization;
using Clutch.API.Domain.Mortgages;

namespace Clutch.API.Tests.Unit.Mortgages;

// Payment N is the disbursal date plus N intervals (022 FR-007). Shared vectors with repaymentDates.test.ts.
public sealed class RepaymentDatesTests
{
    [Fact]
    public void Monthly_one_period_is_one_month_after_disbursal()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2023, 11, 29), 1, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(2023, 12, 29), result);
    }

    [Fact]
    public void Monthly_360_periods_from_29_Nov_2023_ends_29_Nov_2053()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2023, 11, 29), 360, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(2053, 11, 29), result);
    }

    [Fact]
    public void Monthly_360_periods_from_1_Jan_2000_ends_1_Jan_2030()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2000, 1, 1), 360, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(2030, 1, 1), result);
    }

    [Theory]
    [InlineData(1, 2024, 2, 29)]
    [InlineData(2, 2024, 3, 31)]
    [InlineData(3, 2024, 4, 30)]
    public void Monthly_from_31_Jan_anchors_on_the_disbursal_day_and_clamps_to_month_end(
        long periods,
        int year,
        int month,
        int day)
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2024, 1, 31), periods, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(year, month, day), result);
    }

    [Fact]
    public void Weekly_adds_seven_days_per_period()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2000, 1, 1), 3, PaymentFrequency.Weekly);

        Assert.Equal(new DateOnly(2000, 1, 22), result);
    }

    [Fact]
    public void Fortnightly_adds_fourteen_days_per_period()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(2000, 1, 1), 3, PaymentFrequency.Fortnightly);

        Assert.Equal(new DateOnly(2000, 2, 12), result);
    }

    [Theory]
    [InlineData(PaymentFrequency.Weekly)]
    [InlineData(PaymentFrequency.Fortnightly)]
    [InlineData(PaymentFrequency.Monthly)]
    public void Zero_periods_is_null(PaymentFrequency frequency)
    {
        Assert.Null(RepaymentDates.FinalRepaymentDate(new DateOnly(2000, 6, 15), 0, frequency));
    }

    [Theory]
    [InlineData(PaymentFrequency.Weekly, 3_000_000_000L)]
    [InlineData(PaymentFrequency.Fortnightly, 3_000_000_000L)]
    [InlineData(PaymentFrequency.Monthly, 3_000_000_000L)]
    [InlineData(PaymentFrequency.Monthly, long.MaxValue)]
    [InlineData(PaymentFrequency.Weekly, long.MaxValue)]
    public void Overflow_past_31_Dec_9999_returns_null(PaymentFrequency frequency, long periods)
    {
        Assert.Null(RepaymentDates.FinalRepaymentDate(new DateOnly(2000, 1, 1), periods, frequency));
    }

    [Fact]
    public void Monthly_ending_exactly_on_31_Dec_9999_is_accepted()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(9999, 10, 31), 2, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(9999, 12, 31), result);
        Assert.Null(RepaymentDates.FinalRepaymentDate(new DateOnly(9999, 10, 31), 3, PaymentFrequency.Monthly));
    }

    [Fact]
    public void Monthly_one_period_past_December_9999_is_null()
    {
        Assert.Null(RepaymentDates.FinalRepaymentDate(
            new DateOnly(9999, 12, 1), 1, PaymentFrequency.Monthly));
    }

    [Fact]
    public void Smallest_date_with_one_monthly_period()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(1, 1, 1), 1, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(1, 2, 1), result);
    }

    [Fact]
    public void Leap_day_plus_twelve_months_clamps_to_28_Feb()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(4, 2, 29), 12, PaymentFrequency.Monthly);

        Assert.Equal(new DateOnly(5, 2, 28), result);
    }

    [Fact]
    public void Weekly_in_year_50_adds_seven_days()
    {
        var result = RepaymentDates.FinalRepaymentDate(
            new DateOnly(50, 1, 1), 1, PaymentFrequency.Weekly);

        Assert.Equal(new DateOnly(50, 1, 8), result);
    }

    // 041 FR-001, FR-002, FR-006: a weekend date moves to the following Monday. Shared vectors with
    // repaymentDates.test.ts.
    [Theory]
    [InlineData("2023-11-29", 36, PaymentFrequency.Monthly, "2026-11-30")] // Sunday
    [InlineData("2023-11-29", 37, PaymentFrequency.Monthly, "2026-12-29")] // Tuesday, still from disbursal
    [InlineData("2023-11-29", 24, PaymentFrequency.Monthly, "2025-12-01")] // Saturday, into the next month
    [InlineData("2023-11-29", 1, PaymentFrequency.Monthly, "2023-12-29")] // Friday
    [InlineData("2023-11-29", 2, PaymentFrequency.Monthly, "2024-01-29")] // Monday
    [InlineData("2025-12-31", 1, PaymentFrequency.Monthly, "2026-02-02")] // Saturday 31 Jan, the day exists
    [InlineData("2026-01-31", 1, PaymentFrequency.Monthly, "2026-03-02")] // no 31 Feb: Sunday 1 Mar
    [InlineData("2026-01-31", 2, PaymentFrequency.Monthly, "2026-03-31")]
    [InlineData("2026-01-03", 1, PaymentFrequency.Weekly, "2026-01-12")] // Saturday
    [InlineData("2026-01-03", 2, PaymentFrequency.Weekly, "2026-01-19")]
    [InlineData("2026-01-04", 1, PaymentFrequency.Fortnightly, "2026-01-19")] // Sunday
    [InlineData("2026-01-04", 2, PaymentFrequency.Fortnightly, "2026-02-02")]
    [InlineData("2026-01-05", 1, PaymentFrequency.Weekly, "2026-01-12")] // Monday
    [InlineData("9999-12-18", 1, PaymentFrequency.Weekly, "9999-12-27")] // Saturday
    [InlineData("9999-12-10", 3, PaymentFrequency.Weekly, "9999-12-31")] // Friday, the last date
    public void Repayment_date_moves_a_weekend_date_to_the_following_Monday(
        string disbursalDate,
        long periods,
        PaymentFrequency frequency,
        string expected)
    {
        var result = RepaymentDates.RepaymentDate(Iso(disbursalDate), periods, frequency);

        Assert.Equal(Iso(expected), result);
    }

    // 041 FR-008: a monthly disbursal day missing from the month rolls to the 1st of the next month, then the
    // weekend move applies. FinalRepaymentDate keeps clamping. Samples from contracts/repayment-date.md, shared
    // with repaymentDates.test.ts.
    [Theory]
    [InlineData("2023-11-29", 15, "2025-02-28", "2025-03-03")] // no 29 Feb 2025: Saturday 1 Mar, moved
    [InlineData("2023-11-29", 16, "2025-03-29", "2025-03-31")] // back to the 29th, a Saturday
    [InlineData("2025-01-31", 3, "2025-04-30", "2025-05-01")] // no 31 Apr: Thursday 1 May, not Wednesday 30 Apr
    [InlineData("2025-12-31", 1, "2026-01-31", "2026-02-02")] // the 31st exists: not rolled
    [InlineData("2026-01-31", 1, "2026-02-28", "2026-03-02")] // no 31 Feb: Sunday 1 Mar, moved
    [InlineData("9999-10-31", 1, "9999-11-30", "9999-12-01")] // no 31 Nov 9999: Wednesday 1 Dec 9999
    [InlineData("9999-10-31", 2, "9999-12-31", "9999-12-31")] // the last date, a Friday
    [InlineData("2024-01-30", 1, "2024-02-29", "2024-03-01")] // no 30 Feb in a leap year: Friday 1 Mar
    [InlineData("2024-01-29", 1, "2024-02-29", "2024-02-29")] // 29 Feb 2024 exists, a Thursday
    public void Repayment_date_rolls_a_missing_monthly_day_to_the_1st_of_the_next_month(
        string disbursalDate,
        long periods,
        string calculated,
        string expected)
    {
        Assert.Equal(
            Iso(calculated),
            RepaymentDates.FinalRepaymentDate(Iso(disbursalDate), periods, PaymentFrequency.Monthly));
        Assert.Equal(
            Iso(expected),
            RepaymentDates.RepaymentDate(Iso(disbursalDate), periods, PaymentFrequency.Monthly));
    }

    [Fact]
    public void Repayment_date_never_falls_on_a_month_end_the_disbursal_day_misses()
    {
        foreach (var day in new[] { 29, 30, 31 })
        {
            var disbursal = new DateOnly(2023, 1, day);
            for (var period = 1; period <= 120; period++)
            {
                var date = RepaymentDates.RepaymentDate(disbursal, period, PaymentFrequency.Monthly)!.Value;

                Assert.True(date.Day >= day || date.Day <= 3, $"{disbursal:yyyy-MM-dd} period {period}: {date:yyyy-MM-dd}");
            }
        }
    }

    [Theory]
    [InlineData(PaymentFrequency.Weekly)]
    [InlineData(PaymentFrequency.Fortnightly)]
    [InlineData(PaymentFrequency.Monthly)]
    public void Repayment_date_is_never_a_weekend(PaymentFrequency frequency)
    {
        for (var offset = 0; offset < 7; offset++)
        {
            var disbursal = new DateOnly(2024, 1, 27).AddDays(offset);
            for (var period = 1; period <= 120; period++)
            {
                var date = RepaymentDates.RepaymentDate(disbursal, period, frequency)!.Value;

                Assert.NotEqual(DayOfWeek.Saturday, date.DayOfWeek);
                Assert.NotEqual(DayOfWeek.Sunday, date.DayOfWeek);
            }
        }
    }

    [Theory]
    [InlineData("2000-06-15", 0, PaymentFrequency.Monthly)]
    [InlineData("2000-01-01", long.MaxValue, PaymentFrequency.Weekly)]
    [InlineData("9999-12-10", 4, PaymentFrequency.Weekly)]
    [InlineData("9999-12-01", 1, PaymentFrequency.Monthly)]
    public void Repayment_date_is_null_when_the_calculated_date_is(
        string disbursalDate,
        long periods,
        PaymentFrequency frequency)
    {
        Assert.Null(RepaymentDates.RepaymentDate(Iso(disbursalDate), periods, frequency));
    }

    private static DateOnly Iso(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public void Weekly_reaching_exactly_31_Dec_9999_is_accepted()
    {
        Assert.Equal(
            new DateOnly(9999, 12, 31),
            RepaymentDates.FinalRepaymentDate(new DateOnly(9999, 12, 10), 3, PaymentFrequency.Weekly));
        Assert.Null(RepaymentDates.FinalRepaymentDate(new DateOnly(9999, 12, 10), 4, PaymentFrequency.Weekly));
        Assert.Null(RepaymentDates.FinalRepaymentDate(new DateOnly(9999, 12, 17), 3, PaymentFrequency.Weekly));
    }
}

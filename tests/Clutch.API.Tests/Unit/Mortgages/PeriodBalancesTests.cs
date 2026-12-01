using Clutch.API.Domain.Mortgages;
using Clutch.API.Domain.Transactions;

namespace Clutch.API.Tests.Unit.Mortgages;

public sealed class PeriodBalancesTests
{
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static BalancePoint P(DateOnly date, decimal balance) => new(date, balance);

    private static PaymentPoint Paid(DateOnly date, decimal amount) => new(date, amount);

    // 042 FR-001: Incoming reduces a debt stored as negative (inverted by Orient), Outgoing otherwise.
    [Theory]
    [InlineData(TransactionDirection.Incoming, -1000, -900)]
    [InlineData(TransactionDirection.Incoming, 0, -900)]
    [InlineData(TransactionDirection.Incoming, -1000, 50)]
    [InlineData(TransactionDirection.Outgoing, 1000, 900)]
    [InlineData(TransactionDirection.Outgoing, 0, 900)]
    [InlineData(TransactionDirection.Outgoing, 1000, -50)]
    [InlineData(TransactionDirection.Outgoing, 0, 0)]
    public void The_debt_reducing_direction_follows_the_sign_of_the_first_non_zero_balance(
        TransactionDirection expected,
        int first,
        int second)
    {
        var points = new[] { P(D(2026, 1, 1), first), P(D(2026, 2, 1), second) };

        Assert.Equal(expected, PeriodBalances.DebtReducingDirection(points));
    }

    [Fact]
    public void The_debt_reducing_direction_without_balances_is_outgoing() =>
        Assert.Equal(TransactionDirection.Outgoing, PeriodBalances.DebtReducingDirection([]));

    [Fact]
    public void Payment_totals_sum_each_window_including_both_boundary_dates()
    {
        // Windows: [open, 2 Feb], [3 Feb, 2 Mar], [3 Mar, 1 Apr].
        var periods = PeriodBalances.MortgagePeriods(D(2026, 1, 1), 3, PaymentFrequency.Monthly);
        var payments = new[]
        {
            Paid(D(2020, 1, 1), 1m),
            Paid(D(2026, 2, 2), 2m),
            Paid(D(2026, 2, 3), 4m),
            Paid(D(2026, 3, 2), 8.25m),
            Paid(D(2026, 3, 3), 16m),
            Paid(D(2026, 4, 1), 32m),
            Paid(D(2026, 4, 2), 64m),
        };

        Assert.Equal([3m, 12.25m, 48m], PeriodBalances.PaymentTotals(payments, periods, 3));
    }

    [Fact]
    public void A_period_without_a_payment_totals_zero()
    {
        var periods = PeriodBalances.MortgagePeriods(D(2026, 1, 1), 4, PaymentFrequency.Monthly);

        var totals = PeriodBalances.PaymentTotals([Paid(D(2026, 3, 10), 5m)], periods, 4);

        Assert.Equal([0m, 0m, 5m, 0m], totals);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void There_is_one_payment_total_per_balance_entry(int count)
    {
        var periods = PeriodBalances.MortgagePeriods(D(2026, 1, 1), 6, PaymentFrequency.Monthly);

        var totals = PeriodBalances.PaymentTotals([Paid(D(2026, 6, 1), 5m)], periods, count);

        Assert.Equal(Enumerable.Repeat(0m, count), totals);
    }

    [Fact]
    public void Payment_totals_skip_payments_before_the_first_window()
    {
        var periods = PeriodBalances.MonthlyPeriods(D(2026, 1, 15));

        var totals = PeriodBalances.PaymentTotals(
            [Paid(D(2026, 1, 14), 1m), Paid(D(2026, 1, 15), 2m)], periods, 1);

        Assert.Equal([2m], totals);
    }

    // 022: period k ends on its date D(k) and starts the day after D(k - 1). 041: D(k) is the disbursal date plus
    // k intervals, moved to the following Monday when that is a Saturday or Sunday.
    [Fact]
    public void Each_period_ends_on_its_repayment_date_and_period_1_is_open_at_the_start()
    {
        var periods = PeriodBalances.MortgagePeriods(D(2024, 1, 31), 3, PaymentFrequency.Monthly).ToList();

        // No 31 Feb or 31 Apr, so those roll to the 1st (041 FR-008); 31 Mar 2024 is a Sunday.
        Assert.Equal(
            [
                new BalancePeriod(DateOnly.MinValue, D(2024, 3, 1)),
                new BalancePeriod(D(2024, 3, 2), D(2024, 4, 1)),
                new BalancePeriod(D(2024, 4, 2), D(2024, 5, 1)),
            ],
            periods);
    }

    // 041 FR-004, FR-008: no 29 Feb 2025, so the period ends on Saturday 1 Mar moved to Monday 3 Mar.
    [Fact]
    public void A_missing_day_period_ends_on_the_rolled_and_moved_date_and_the_next_starts_the_day_after()
    {
        var periods = PeriodBalances.MortgagePeriods(D(2023, 11, 29), 16, PaymentFrequency.Monthly).ToList();

        // 29 Jan 2025 is a Wednesday, 29 Mar 2025 a Saturday.
        Assert.Equal(new BalancePeriod(D(2025, 1, 30), D(2025, 3, 3)), periods[14]);
        Assert.Equal(new BalancePeriod(D(2025, 3, 4), D(2025, 3, 31)), periods[15]);
    }

    [Fact]
    public void A_balance_on_the_rolled_date_is_in_the_February_period()
    {
        var points = new[] { P(D(2025, 1, 29), 480m), P(D(2025, 3, 3), 470m) };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 360, PaymentFrequency.Monthly));

        Assert.Equal(15, balances.Count);
        Assert.Equal(480m, balances[13]);
        Assert.Equal(470m, balances[14]);
    }

    // 041 FR-002, FR-004: only the weekend date moves; the next one is still counted from the disbursal date.
    [Fact]
    public void A_weekend_period_ends_on_the_following_Monday_and_the_next_starts_the_day_after()
    {
        var periods = PeriodBalances.MortgagePeriods(D(2023, 11, 29), 37, PaymentFrequency.Monthly).ToList();

        // 29 Oct 2026 is a Thursday, 29 Nov 2026 a Sunday, 29 Dec 2026 a Tuesday.
        Assert.Equal(new BalancePeriod(D(2026, 10, 30), D(2026, 11, 30)), periods[35]);
        Assert.Equal(new BalancePeriod(D(2026, 12, 1), D(2026, 12, 29)), periods[36]);
    }

    // 041 SC-001 (spec US1 scenario 2): the Monday repayment belongs to the period it was moved into.
    [Fact]
    public void A_balance_on_the_moved_date_is_in_that_period_and_the_next_period_is_blank()
    {
        var points = new[] { P(D(2026, 10, 29), 342_000m), P(D(2026, 11, 30), 341_841.51m) };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 360, PaymentFrequency.Monthly));

        Assert.Equal(36, balances.Count);
        Assert.Equal(341_841.51m, balances[35]);
    }

    [Fact]
    public void Duration_360_monthly_from_29_Nov_2023_gives_360_windows_ending_on_each_period_date()
    {
        var disbursal = D(2023, 11, 29);

        var periods = PeriodBalances.MortgagePeriods(disbursal, 360, PaymentFrequency.Monthly).ToList();

        Assert.Equal(360, periods.Count);
        Assert.Equal(DateOnly.MinValue, periods[0].Start);
        Assert.Equal(D(2023, 12, 29), periods[0].End);
        Assert.Equal(D(2023, 12, 30), periods[1].Start);
        Assert.Equal(D(2024, 1, 29), periods[1].End);
        // 29 Nov 2053 is a Saturday.
        Assert.Equal(D(2053, 12, 1), periods[^1].End);
        for (var k = 1; k <= 360; k++)
        {
            Assert.Equal(RepaymentDates.RepaymentDate(disbursal, k, PaymentFrequency.Monthly), periods[k - 1].End);
        }
    }

    [Theory]
    [InlineData(PaymentFrequency.Weekly, 7)]
    [InlineData(PaymentFrequency.Fortnightly, 14)]
    public void Weekly_and_fortnightly_periods_step_by_whole_weeks(PaymentFrequency frequency, int days)
    {
        var disbursal = D(2026, 1, 5);

        var periods = PeriodBalances.MortgagePeriods(disbursal, 2, frequency).ToList();

        Assert.Equal(
            [
                new BalancePeriod(DateOnly.MinValue, disbursal.AddDays(days)),
                new BalancePeriod(disbursal.AddDays(days + 1), disbursal.AddDays(2 * days)),
            ],
            periods);
    }

    [Fact]
    public void Mortgage_periods_stop_before_a_date_past_31_Dec_9999()
    {
        // Saved under the old rule: 9999-12-10 + 4 weeks passes 31 Dec 9999 (unreachable for validated input).
        var periods = PeriodBalances.MortgagePeriods(D(9999, 12, 10), 4, PaymentFrequency.Weekly).ToList();

        Assert.Equal(3, periods.Count);
        Assert.Equal(D(9999, 12, 31), periods[^1].End);
    }

    [Fact]
    public void Transactions_on_a_period_date_give_its_end_of_day_balance_the_last_by_order()
    {
        var points = new[]
        {
            P(D(2023, 12, 28), 300m),
            P(D(2023, 12, 29), 200m),
            P(D(2023, 12, 29), 150m),
            P(D(2024, 1, 29), 100m),
        };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 3, PaymentFrequency.Monthly));

        Assert.Equal<decimal?>([150m, 100m], balances);
    }

    [Fact]
    public void With_no_transaction_on_the_date_the_previous_balance_is_used_and_the_next_day_is_ignored()
    {
        var points = new[]
        {
            P(D(2023, 12, 20), 300m),
            P(D(2023, 12, 30), 250m), // the day after period 1's date
            P(D(2024, 2, 1), 200m),
        };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 6, PaymentFrequency.Monthly));

        // Period 1 (29 Dec): 300. Period 2 (29 Jan): 250. Period 3 (29 Feb): 200; later periods omitted.
        Assert.Equal<decimal?>([300m, 250m, 200m], balances);
    }

    [Fact]
    public void Periods_dated_before_the_first_transaction_are_blank()
    {
        var points = new[] { P(D(2024, 2, 10), 50m) };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 6, PaymentFrequency.Monthly));

        Assert.Equal<decimal?>([null, null, 50m], balances);
    }

    [Fact]
    public void The_latest_transaction_between_periods_3_and_4_shows_in_period_4_and_later_periods_are_omitted()
    {
        var points = new[] { P(D(2023, 12, 1), 500m), P(D(2024, 3, 10), 400m) };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 12, PaymentFrequency.Monthly));

        // Dates: 29 Dec, 29 Jan, 29 Feb, 29 Mar. 10 Mar falls between periods 3 and 4.
        Assert.Equal<decimal?>([500m, 500m, 500m, 400m], balances);
    }

    [Fact]
    public void The_latest_transaction_before_period_1s_date_shows_in_period_1()
    {
        var points = new[] { P(D(2023, 11, 1), 700m), P(D(2023, 12, 5), 650m) };

        var balances = PeriodBalances.Lookup(
            points, PeriodBalances.MortgagePeriods(D(2023, 11, 29), 12, PaymentFrequency.Monthly));

        Assert.Equal<decimal?>([650m], balances);
    }

    [Fact]
    public void A_balance_is_the_last_one_on_or_before_the_period_end()
    {
        var points = new[]
        {
            P(D(2026, 1, 10), 100m),
            P(D(2026, 2, 15), 90m),
            P(D(2026, 2, 20), 80m),
            P(D(2026, 4, 2), 70m),
        };

        var balances = PeriodBalances.Lookup(points, PeriodBalances.MonthlyPeriods(D(2026, 1, 1)));

        // Jan: 100. Feb: 80 (last in period). Mar: no transaction, so 80 carries. Apr: 70 (latest point's period).
        Assert.Equal<decimal?>([100m, 80m, 80m, 70m], balances);
    }

    [Fact]
    public void Periods_ending_before_the_first_balance_are_blank()
    {
        var points = new[] { P(D(2026, 3, 10), 50m) };

        var balances = PeriodBalances.Lookup(points, PeriodBalances.MonthlyPeriods(D(2026, 1, 1)));

        Assert.Equal<decimal?>([null, null, 50m], balances);
    }

    [Fact]
    public void A_balance_is_never_carried_into_a_period_starting_after_the_latest_balance_date()
    {
        var points = new[] { P(D(2026, 1, 10), 50m) };
        var periods = PeriodBalances.MortgagePeriods(D(2026, 1, 1), 12, PaymentFrequency.Monthly);

        var balances = PeriodBalances.Lookup(points, periods);

        // Period 1 [.., 2 Feb] (1 Feb 2026 is a Sunday) holds the point; period 2 starts after it.
        Assert.Equal<decimal?>([50m], balances);
    }

    [Fact]
    public void Trailing_blanks_are_omitted_but_leading_blanks_stay()
    {
        var points = new[] { P(D(2026, 2, 10), 5m) };

        var balances = PeriodBalances.Lookup(points, PeriodBalances.MonthlyPeriods(D(2026, 1, 1)));

        Assert.Equal<decimal?>([null, 5m], balances);
    }

    [Fact]
    public void Same_day_points_keep_the_order_given_so_the_last_one_wins()
    {
        var points = new[]
        {
            P(D(2026, 1, 10), 100m),
            P(D(2026, 1, 10), 60m),
        };

        var balances = PeriodBalances.Lookup(points, PeriodBalances.MonthlyPeriods(D(2026, 1, 1)));

        Assert.Equal<decimal?>([60m], balances);
    }

    [Fact]
    public void Orient_inverts_a_debt_stored_as_negative_so_the_column_starts_positive()
    {
        var points = new[] { P(D(2026, 1, 1), -500m), P(D(2026, 2, 1), -100m), P(D(2026, 3, 1), 50m) };

        var oriented = PeriodBalances.Orient(points);

        Assert.Equal([500m, 100m, -50m], oriented.Select(point => point.Balance));
    }

    [Fact]
    public void Orient_keeps_positive_balances_and_goes_negative_only_after_crossing_zero()
    {
        var points = new[] { P(D(2026, 1, 1), 0m), P(D(2026, 2, 1), 500m), P(D(2026, 3, 1), -20m) };

        Assert.Equal([0m, 500m, -20m], PeriodBalances.Orient(points).Select(point => point.Balance));
    }

    [Fact]
    public void Orient_of_no_points_is_empty() =>
        Assert.Empty(PeriodBalances.Orient([]));

    [Fact]
    public void No_points_gives_no_balances() =>
        Assert.Empty(PeriodBalances.Lookup([], PeriodBalances.MonthlyPeriods(D(2026, 1, 1))));

    [Fact]
    public void Monthly_fallback_periods_anchor_the_day_and_clamp_to_month_end()
    {
        var periods = PeriodBalances.MonthlyPeriods(D(2026, 1, 31)).Take(3).ToList();

        Assert.Equal(D(2026, 1, 31), periods[0].Start);
        Assert.Equal(D(2026, 2, 27), periods[0].End);
        Assert.Equal(D(2026, 2, 28), periods[1].Start);
        Assert.Equal(D(2026, 3, 30), periods[1].End);
        Assert.Equal(D(2026, 3, 31), periods[2].Start);
    }

    [Fact]
    public void Irregular_period_lengths_each_use_their_own_end()
    {
        // Monthly from the 31st: [31 Jan, 27 Feb], [28 Feb, 30 Mar], [31 Mar, ...].
        var points = new[]
        {
            P(D(2026, 2, 27), 10m),
            P(D(2026, 2, 28), 20m),
            P(D(2026, 3, 30), 30m),
        };

        var balances = PeriodBalances.Lookup(points, PeriodBalances.MonthlyPeriods(D(2026, 1, 31)));

        Assert.Equal<decimal?>([10m, 30m], balances);
    }

    // 022 shifted the repayment date rule by one interval and 041 moves weekend repayment dates; the 020 fallback
    // windows must not move (28 Feb and 31 May 2026 are weekends).
    [Fact]
    public void Monthly_fallback_windows_are_unchanged_by_the_repayment_date_rule()
    {
        Assert.Equal(
            [
                new BalancePeriod(D(2026, 1, 31), D(2026, 2, 27)),
                new BalancePeriod(D(2026, 2, 28), D(2026, 3, 30)),
                new BalancePeriod(D(2026, 3, 31), D(2026, 4, 29)),
                new BalancePeriod(D(2026, 4, 30), D(2026, 5, 30)),
            ],
            PeriodBalances.MonthlyPeriods(D(2026, 1, 31)).Take(4));
        Assert.Equal(
            [
                new BalancePeriod(D(2026, 1, 1), D(2026, 1, 31)),
                new BalancePeriod(D(2026, 2, 1), D(2026, 2, 28)),
            ],
            PeriodBalances.MonthlyPeriods(D(2026, 1, 1)).Take(2));
    }

    [Fact]
    public void Periods_stop_at_the_last_representable_date()
    {
        var periods = PeriodBalances.MonthlyPeriods(D(9999, 11, 15)).ToList();

        Assert.Equal(2, periods.Count);
        Assert.Equal(D(9999, 12, 15), periods[1].Start);
        Assert.Equal(DateOnly.MaxValue, periods[1].End);
    }
}

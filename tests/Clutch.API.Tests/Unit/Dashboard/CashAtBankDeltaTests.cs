using Clutch.API.Domain.Dashboard;

namespace Clutch.API.Tests.Unit.Dashboard;

public sealed class CashAtBankDeltaTests
{
    private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly DateOnly AsOf = new(2026, 5, 20);

    private static CashAccount Account(Guid id, string description = "Everyday", string currency = "AUD") =>
        new(id, description, currency);

    private static CashBalance Balance(Guid id, int month, int day, decimal amount, int sequence = 1) =>
        new(id, new DateOnly(2026, month, day), sequence, amount);

    private static CashAvailable Available(Guid id, int month, int day, decimal amount) =>
        new(id, new DateOnly(2026, month, day), amount);

    private static CashDeltaChart Single(
        IReadOnlyList<CashBalance> balances,
        IReadOnlyList<CashAvailable>? available = null,
        params CashAccount[] accounts) =>
        Assert.Single(CashAtBankDelta.Calculate(
            accounts.Length == 0 ? [Account(First)] : accounts, balances, available ?? [], AsOf));

    private static IEnumerable<(int Month, decimal Delta)> Deltas(CashDeltaChart chart) =>
        chart.Months.Select(month => (month.Month.Month, month.Delta));

    [Fact]
    public void A_rise_and_a_fall_show_the_difference_from_the_prior_month_end()
    {
        var chart = Single([Balance(First, 1, 31, 100m), Balance(First, 2, 28, 150m), Balance(First, 3, 31, 120m)]);

        Assert.Equal([(2, 50m), (3, -30m), (4, 0m)], Deltas(chart));
        Assert.Equal([150m, 120m, 120m], chart.Months.Select(month => month.Total));
    }

    [Fact]
    public void Accounts_are_summed()
    {
        var chart = Single(
            [Balance(First, 1, 5, 100m), Balance(Second, 1, 6, 80m), Balance(First, 2, 5, 150m), Balance(Second, 2, 6, 60m)],
            null,
            Account(First), Account(Second, "Savings"));

        Assert.Equal(30m, chart.Months[0].Delta);
        Assert.Equal(210m, chart.Months[0].Total);
    }

    [Fact]
    public void A_value_carries_forward_from_a_prior_month_and_months_are_never_skipped()
    {
        var chart = Single([Balance(First, 1, 10, 100m), Balance(First, 4, 2, 175.5m)]);

        Assert.Equal([(2, 0m), (3, 0m), (4, 75.5m)], Deltas(chart));
    }

    [Fact]
    public void An_account_counts_as_zero_before_its_first_value_and_one_with_no_data_stays_zero()
    {
        var chart = Single(
            [Balance(First, 1, 10, 100m), Balance(Second, 2, 10, 10_000m)],
            null,
            Account(First), Account(Second, "New"), Account(Guid.NewGuid(), "Empty"));

        Assert.Equal(10_000m, chart.Months[0].Delta);
        Assert.Equal(3, chart.Accounts.Count);
        Assert.Equal(3, chart.Months[0].Accounts.Count);
    }

    [Fact]
    public void The_last_balance_of_a_day_by_sequence_counts()
    {
        var chart = Single(
            [Balance(First, 1, 31, 100m), Balance(First, 2, 28, 300m, 2), Balance(First, 2, 28, 200m, 1)]);

        Assert.Equal(200m, chart.Months[0].Delta);
    }

    [Fact]
    public void The_current_month_is_not_charted_because_it_has_not_ended()
    {
        var chart = Single(
            [Balance(First, 3, 1, 100m), Balance(First, 4, 30, 110m), Balance(First, 5, 1, 999m)],
            [Available(First, 5, 2, 5000m)]);

        Assert.Equal([(4, 10m)], Deltas(chart));
        Assert.Equal(110m, chart.Months[0].Total);
        Assert.Null(chart.Months[0].Accounts[0].AvailableBalance);
    }

    [Fact]
    public void A_negative_balance_without_an_available_amount_counts_as_zero()
    {
        var chart = Single(
            [Balance(First, 3, 1, 100m), Balance(Second, 3, 1, -40m), Balance(Second, 4, 1, -90m)],
            null,
            Account(First), Account(Second, "Loan"));

        Assert.Equal(0m, chart.Months[0].Delta);
        Assert.Equal(100m, chart.Months[0].Total);
        // The recorded balance is still reported.
        Assert.Equal(-90m, chart.Months[0].Accounts[1].Balance);
    }

    [Fact]
    public void A_loan_counts_only_its_redraw_once_it_has_an_available_amount()
    {
        var chart = Single(
            [Balance(First, 2, 1, -500m), Balance(First, 4, 1, -450m)],
            [Available(First, 3, 15, 80m)]);

        Assert.Equal([(3, 80m), (4, 0m)], Deltas(chart));
        Assert.Equal([80m, 80m], chart.Months.Select(month => month.Total));
    }

    [Fact]
    public void A_negative_available_amount_keeps_its_sign()
    {
        var chart = Single([Balance(First, 3, 1, 100m)], [Available(First, 4, 1, -25m)]);

        Assert.Equal(-25m, chart.Months[0].Total);
    }

    [Fact]
    public void Fewer_than_two_month_ends_with_data_give_a_chart_with_no_months()
    {
        Assert.Empty(Single([]).Months);
        Assert.Empty(Single([Balance(First, 4, 1, 100m)]).Months);
        Assert.Empty(Single([Balance(First, 5, 1, 100m)]).Months);
    }

    [Fact]
    public void No_accounts_give_no_charts() =>
        Assert.Empty(CashAtBankDelta.Calculate([], [], [], AsOf));

    [Fact]
    public void Currencies_are_charted_separately_ordered_by_code_and_accounts_by_description()
    {
        var third = Guid.NewGuid();
        var charts = CashAtBankDelta.Calculate(
            [Account(First, "Zed", "USD"), Account(Second, "Beta"), Account(third, "Alpha")],
            [Balance(First, 1, 1, 7m), Balance(Second, 3, 1, 5m)],
            [],
            AsOf);

        Assert.Equal(["AUD", "USD"], charts.Select(chart => chart.CurrencyCode));
        Assert.Equal(["Alpha", "Beta"], charts[0].Accounts.Select(account => account.Description));
        Assert.Equal([4], charts[0].Months.Select(month => month.Month.Month));
        Assert.Equal([2, 3, 4], charts[1].Months.Select(month => month.Month.Month));
    }

    [Fact]
    public void An_available_amount_takes_precedence_over_a_balance()
    {
        var chart = Single(
            [Balance(First, 1, 31, 100m), Balance(First, 2, 20, 500m)],
            [Available(First, 2, 10, 130m)]);

        Assert.Equal(130m, chart.Months[0].Total);
        // The switch from the balance to the available amount shows in full.
        Assert.Equal(30m, chart.Months[0].Delta);
    }

    [Fact]
    public void An_available_amount_is_carried_forward_over_newer_balances()
    {
        var chart = Single(
            [Balance(First, 2, 1, 100m), Balance(First, 4, 18, 900m)],
            [Available(First, 3, 15, 250m)]);

        Assert.Equal([(3, 150m), (4, 0m)], Deltas(chart));
        Assert.Equal(250m, chart.Months[1].Total);
    }

    [Fact]
    public void Each_account_reports_its_latest_available_amount_and_balance_or_none()
    {
        var chart = Single(
            [Balance(First, 1, 5, 100m), Balance(Second, 1, 5, 40m), Balance(First, 2, 5, 110m)],
            [Available(First, 1, 20, 300m), Available(First, 2, 20, 320m)],
            Account(First, "Alpha"), Account(Second, "Beta"));

        Assert.Equal(
            [new CashAccountValue(First, 320m, 110m), new CashAccountValue(Second, null, 40m)],
            chart.Months[0].Accounts);
        Assert.Equal(360m, chart.Months[0].Total);
        Assert.Equal(20m, chart.Months[0].Delta);
    }

    [Fact]
    public void An_available_amount_alone_starts_the_chart()
    {
        var chart = Single([], [Available(First, 3, 31, 10m)]);

        Assert.Equal([(4, 0m)], Deltas(chart));
    }
}

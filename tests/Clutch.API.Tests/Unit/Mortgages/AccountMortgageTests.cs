using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Mortgages;

namespace Clutch.API.Tests.Unit.Mortgages;

public sealed class AccountMortgageTests
{
    private static readonly DateOnly First = new(2000, 1, 1);

    [Fact]
    public void A_new_account_has_no_mortgage_details_and_version_0()
    {
        Assert.True(Account.TryCreate("owner", "Home loan", "AUD", out var account));

        Assert.False(account!.HasMortgageDetails);
        Assert.Null(account.MortgageOpeningBalance);
        Assert.Null(account.MortgageDisbursalDate);
        Assert.Null(account.MortgageDuration);
        Assert.Null(account.MortgagePaymentFrequency);
        Assert.Equal(0, account.MortgageVersion);
    }

    [Fact]
    public void Rate_changes_are_built_for_the_account_ordered_by_effective_date()
    {
        var accountId = Guid.NewGuid();

        var changes = InterestRateChange.ForAccount(
            accountId,
            Changes((7m, First.AddMonths(6)), (5m, First), (6m, First.AddMonths(3))));

        Assert.Equal(
            [First, First.AddMonths(3), First.AddMonths(6)],
            changes.Select(change => change.EffectiveDate));
        Assert.Equal([5m, 6m, 7m], changes.Select(change => change.NewInterestRate));
        Assert.All(changes, change => Assert.Equal(accountId, change.AccountId));
        Assert.Equal(3, changes.Select(change => change.Id).Distinct().Count());
    }

    [Fact]
    public void Each_call_builds_new_rate_change_rows()
    {
        var accountId = Guid.NewGuid();
        var original = InterestRateChange.ForAccount(accountId, Changes((5m, First)));

        var replacement = InterestRateChange.ForAccount(accountId, Changes((5m, First)));

        Assert.DoesNotContain(replacement, change => original.Any(item => item.Id == change.Id));
    }

    private static List<RateChangeValue> Changes(params (decimal Rate, DateOnly Date)[] values) =>
        values.Select(value => new RateChangeValue(value.Rate, value.Date)).ToList();
}

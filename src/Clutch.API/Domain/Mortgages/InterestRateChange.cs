namespace Clutch.API.Domain.Mortgages;

public sealed record RateChangeValue(decimal NewInterestRate, DateOnly EffectiveDate);

public sealed class InterestRateChange
{
    public const int MaximumPerAccount = 60;

    private InterestRateChange()
    {
    }

    private InterestRateChange(Guid accountId, decimal newInterestRate, DateOnly effectiveDate)
    {
        Id = Guid.NewGuid();
        AccountId = accountId;
        NewInterestRate = newInterestRate;
        EffectiveDate = effectiveDate;
    }

    public Guid Id { get; private set; }

    public Guid AccountId { get; private set; }

    public decimal NewInterestRate { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    // Builds the whole rate-change set of an account from values already checked by MortgageValidator.
    public static List<InterestRateChange> ForAccount(Guid accountId, IReadOnlyList<RateChangeValue> values) =>
        values
            .OrderBy(change => change.EffectiveDate)
            .Select(change => new InterestRateChange(accountId, change.NewInterestRate, change.EffectiveDate))
            .ToList();
}

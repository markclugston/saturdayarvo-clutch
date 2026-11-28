namespace Clutch.API.Domain.Accounts;

// Immutable once stored: a correction deletes the entry and adds another.
public sealed class AvailableBalance
{
    private AvailableBalance()
    {
    }

    private AvailableBalance(Guid accountId, ValidAvailableBalance values)
    {
        Id = Guid.NewGuid();
        AccountId = accountId;
        BalanceDate = values.BalanceDate;
        Amount = values.Amount;
    }

    public Guid Id { get; private set; }

    public Guid AccountId { get; private set; }

    public DateOnly BalanceDate { get; private set; }

    public decimal Amount { get; private set; }

    // Builds an entry from values already checked by AvailableBalanceValidator.
    public static AvailableBalance Create(Guid accountId, ValidAvailableBalance values) =>
        new(accountId, values);
}

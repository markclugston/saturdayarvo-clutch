using System.Globalization;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.AvailableBalances;

// Request and response shapes of specs/034-account-available-balance/contracts/available-balances.md.
// The request record is the body's shape for the API description; the endpoint reads each value,
// so one of the wrong type is named.
public sealed record AvailableBalanceRequest(string? BalanceDate, decimal? Amount);

// The amount is an invariant decimal string, sign included, at the account currency's precision.
public sealed record AvailableBalanceItem(Guid Id, string BalanceDate, string Amount)
{
    public static AvailableBalanceItem From(Guid id, DateOnly balanceDate, decimal amount, Currency currency) =>
        new(id, AvailableBalanceText.Date(balanceDate), AvailableBalanceText.Amount(amount, currency));

    public static AvailableBalanceItem From(AvailableBalance balance, Currency currency) =>
        From(balance.Id, balance.BalanceDate, balance.Amount, currency);
}

internal static class AvailableBalanceText
{
    public static string Date(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Amount(decimal amount, Currency currency) =>
        amount.ToString($"F{currency.MinorUnits}", CultureInfo.InvariantCulture);
}

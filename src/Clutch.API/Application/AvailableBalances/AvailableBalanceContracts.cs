using System.Globalization;
using System.Text.Json;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Application.AvailableBalances;

// Request and response shapes of specs/033-account-available-balance/contracts/available-balances.md.
// Values arrive as raw JSON, so a badly shaped one becomes a field error from the validator rather
// than a generic JSON error.
public sealed record AvailableBalanceRequest(JsonElement? BalanceDate, JsonElement? Amount);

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

using System.Globalization;
using System.Text;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Assets;

public sealed record AssetAuditDetails(
    string Name,
    string? Description,
    string CurrencyCode,
    IReadOnlyList<AssetAuditAccount>? IncomeAccounts = null,
    IReadOnlyList<AssetAuditAccount>? ExpenseAccounts = null);

public sealed record AssetAuditAccount(Guid AccountId, IReadOnlyList<string> Descriptions);

public sealed record AssetAuditValuation(decimal Value, DateOnly ValuationDate);

// Descriptions of the asset audit events. Never truncated: the audit column is unlimited.
public static class AssetAuditText
{
    public static string Created(
        Guid assetId,
        AssetAuditDetails details,
        IReadOnlyList<AssetAuditValuation> added) =>
        Snapshot($"Asset {assetId} was created.", details, "Valuations added", added);

    public static string Deleted(
        Guid assetId,
        AssetAuditDetails details,
        IReadOnlyList<AssetAuditValuation> removed) =>
        Snapshot($"Asset {assetId} was deleted.", details, "Valuations removed", removed);

    public static string Updated(
        Guid assetId,
        AssetAuditDetails before,
        AssetAuditDetails after,
        IReadOnlyList<AssetAuditValuation> added,
        IReadOnlyList<AssetAuditValuation> removed)
    {
        var text = new StringBuilder($"Asset {assetId} was updated.");
        AppendChange(text, "Name", before.Name, after.Name);
        AppendChange(text, "Description", before.Description, after.Description);
        AppendValuations(text, "Valuations added", added, after.CurrencyCode);
        AppendValuations(text, "Valuations removed", removed, before.CurrencyCode);
        var oldIncome = before.IncomeAccounts ?? [];
        var currentIncome = after.IncomeAccounts ?? [];
        AppendChange(
            text,
            "Income accounts",
            AccountList(oldIncome.Select(entry => entry.AccountId)),
            AccountList(currentIncome.Select(entry => entry.AccountId)));
        var oldExpense = before.ExpenseAccounts ?? [];
        var currentExpense = after.ExpenseAccounts ?? [];
        AppendChange(
            text,
            "Expense accounts",
            AccountList(oldExpense.Select(entry => entry.AccountId)),
            AccountList(currentExpense.Select(entry => entry.AccountId)));
        // Descriptions are compared per account id: an account is at most once in a list.
        foreach (var entry in currentIncome)
        {
            AppendDescriptions(
                text,
                $"Income descriptions added for account {entry.AccountId}",
                Missing(entry.Descriptions, DescriptionsOf(oldIncome, entry.AccountId)));
        }

        foreach (var entry in oldIncome)
        {
            AppendDescriptions(
                text,
                $"Income descriptions removed for account {entry.AccountId}",
                Missing(entry.Descriptions, DescriptionsOf(currentIncome, entry.AccountId)));
        }

        foreach (var entry in currentExpense)
        {
            AppendDescriptions(
                text,
                $"Expense descriptions added for account {entry.AccountId}",
                Missing(entry.Descriptions, DescriptionsOf(oldExpense, entry.AccountId)));
        }

        foreach (var entry in oldExpense)
        {
            AppendDescriptions(
                text,
                $"Expense descriptions removed for account {entry.AccountId}",
                Missing(entry.Descriptions, DescriptionsOf(currentExpense, entry.AccountId)));
        }

        return text.ToString();
    }

    public static string EditRejected(Guid assetId, string rejectedUserId, Guid activeEditId) =>
        $"An edit of asset {assetId} by user {rejectedUserId} was rejected because edit {activeEditId} is active.";

    public static string EditEnded(Guid assetId, Guid editId, string endedByUserId) =>
        $"Edit {editId} of asset {assetId} was ended by user {endedByUserId}.";

    private static string Snapshot(
        string opening,
        AssetAuditDetails details,
        string label,
        IReadOnlyList<AssetAuditValuation> valuations)
    {
        var text = new StringBuilder(opening);
        text.Append(CultureInfo.InvariantCulture, $" Name: {details.Name}.");
        if (details.Description is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $" Description: {details.Description}.");
        }

        text.Append(CultureInfo.InvariantCulture, $" Currency: {details.CurrencyCode}.");
        AppendValuations(text, label, valuations, details.CurrencyCode);
        return text.ToString();
    }

    private static void AppendChange(StringBuilder text, string label, string? before, string? after)
    {
        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            text.Append(
                CultureInfo.InvariantCulture,
                $" {label} changed from {before ?? "(none)"} to {after ?? "(none)"}.");
        }
    }

    private static string? AccountList(IEnumerable<Guid> accountIds)
    {
        var list = string.Join(", ", accountIds);
        return list.Length == 0 ? null : list;
    }

    private static IReadOnlyList<string> DescriptionsOf(
        IReadOnlyList<AssetAuditAccount> entries,
        Guid accountId) =>
        entries.FirstOrDefault(entry => entry.AccountId == accountId)?.Descriptions ?? [];

    // Compared by NameKey, as uniqueness is: a change of letter case alone changes no rule.
    private static List<string> Missing(IReadOnlyList<string> from, IReadOnlyList<string> other)
    {
        var keys = other.Select(NameKey.For).ToHashSet(StringComparer.Ordinal);
        return from.Where(description => !keys.Contains(NameKey.For(description))).ToList();
    }

    private static void AppendDescriptions(StringBuilder text, string label, List<string> descriptions)
    {
        if (descriptions.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" {label}: ");
            text.AppendJoin("; ", descriptions);
            text.Append('.');
        }
    }

    private static void AppendValuations(
        StringBuilder text,
        string label,
        IReadOnlyList<AssetAuditValuation> valuations,
        string currencyCode)
    {
        if (valuations.Count == 0)
        {
            return;
        }

        var minorUnits = Currency.TryGet(currencyCode, out var currency) ? currency!.MinorUnits : 2;
        var format = $"F{minorUnits}";
        text.Append(CultureInfo.InvariantCulture, $" {label}: ");
        text.AppendJoin("; ", valuations.Select(valuation => string.Create(
            CultureInfo.InvariantCulture,
            $"{valuation.Value.ToString(format, CultureInfo.InvariantCulture)} {currencyCode} on {valuation.ValuationDate:yyyy-MM-dd}")));
        text.Append('.');
    }
}

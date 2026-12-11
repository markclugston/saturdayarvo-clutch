using Clutch.API.Domain.Mortgages;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Accounts;

public sealed class Account
{
    private Account()
    {
    }

    private Account(string ownerUserId, string description, string currencyCode)
    {
        Id = Guid.NewGuid();
        OwnerUserId = ownerUserId;
        Description = description.Trim();
        CurrencyCode = currencyCode;
    }

    public Guid Id { get; private set; }

    public string? OwnerUserId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateTimeOffset? LastSuccessfulImportAtUtc { get; private set; }

    public Guid? ActiveImportId { get; private set; }

    /// <summary>The configuration used by the last successful import, if it still exists.</summary>
    public Guid? CsvFileConfigurationId { get; private set; }

    /// <summary>
    /// Mortgage details, all null together. They reach the database only through the mortgage
    /// service's conditional update (checked by <see cref="MortgageVersion"/>), never by tracked
    /// changes, so description edits and imports never conflict with a mortgage save.
    /// </summary>
    public decimal? MortgageOpeningBalance { get; private set; }

    public DateOnly? MortgageDisbursalDate { get; private set; }

    public int? MortgageDuration { get; private set; }

    public PaymentFrequency? MortgagePaymentFrequency { get; private set; }

    /// <summary>Moves on every mortgage save; 0 until the first save.</summary>
    public int MortgageVersion { get; private set; }

    public bool HasMortgageDetails =>
        MortgageOpeningBalance is not null
        && MortgageDisbursalDate is not null
        && MortgageDuration is not null
        && MortgagePaymentFrequency is not null;

    public static bool TryCreate(
        string? ownerUserId,
        string? description,
        string? currencyCode,
        out Account? account)
    {
        if (string.IsNullOrWhiteSpace(ownerUserId)
            || !AccountDescriptionValidator.IsValid(description)
            || !Currency.TryGet(currencyCode, out _))
        {
            account = null;
            return false;
        }

        account = new Account(ownerUserId, description!, currencyCode!);
        return true;
    }

    public bool TryUpdateDescription(string? description)
    {
        if (!AccountDescriptionValidator.IsValid(description))
        {
            return false;
        }

        Description = description!.Trim();
        return true;
    }

    public bool TryAcquireImport(Guid importId)
    {
        if (importId == Guid.Empty || ActiveImportId is not null)
        {
            return false;
        }

        ActiveImportId = importId;
        return true;
    }

    public bool TryReleaseImport(Guid importId)
    {
        if (ActiveImportId != importId)
        {
            return false;
        }

        ActiveImportId = null;
        return true;
    }

    public void MarkSuccessfulImport(DateTimeOffset completedAtUtc) =>
        LastSuccessfulImportAtUtc = completedAtUtc;

    public void RememberCsvFileConfiguration(Guid? csvFileConfigurationId) =>
        CsvFileConfigurationId = csvFileConfigurationId;
}

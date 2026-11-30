using Clutch.API.Api.ProblemDetails;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Accounts;

public sealed class AccountService(AppDbContext dbContext)
{
    public async Task<IReadOnlyList<Account>> GetOwnedAccountsAsync(
        string ownerUserId,
        CancellationToken cancellationToken) =>
        await OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .OrderBy(account => account.Description)
            .ToListAsync(cancellationToken);

    public async Task<Account> CreateAsync(
        string ownerUserId,
        string? description,
        string? currencyCode,
        CancellationToken cancellationToken)
    {
        var validationErrors = new Dictionary<string, string[]>();
        var descriptionError = AccountDescriptionValidator.Validate(description);
        if (descriptionError != AccountDescriptionError.None)
        {
            validationErrors.Add("description", [DescriptionMessage(descriptionError)]);
        }

        if (!Currency.TryGet(currencyCode, out _))
        {
            validationErrors.Add("currencyCode", ["Select a supported currency."]);
        }

        if (validationErrors.Count > 0)
        {
            throw InvalidAccountDetails(validationErrors);
        }

        if (!Account.TryCreate(ownerUserId, description, currencyCode, out var account)
            || account is null)
        {
            throw InvalidAccountDetails(validationErrors);
        }

        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);
        return account;
    }

    public Task<Account?> GetOwnedAsync(
        string ownerUserId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        OwnedAccounts(ownerUserId)
            .AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public async Task<Account> UpdateDescriptionAsync(
        string ownerUserId,
        Guid accountId,
        string? description,
        CancellationToken cancellationToken)
    {
        var account = await OwnedAccounts(ownerUserId)
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);
        if (account is null)
        {
            throw AccountNotFound();
        }

        if (!account.TryUpdateDescription(description))
        {
            throw InvalidAccountDescription(AccountDescriptionValidator.Validate(description));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return account;
    }

    public static IReadOnlyList<Currency> GetCurrencies() => Currency.All;

    private IQueryable<Account> OwnedAccounts(string ownerUserId) =>
        dbContext.Accounts.Where(account => account.OwnerUserId == ownerUserId);

    private static ApiProblemException InvalidAccountDetails(
        IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The account details are invalid.",
            "Provide a supported currency and a description without financial identifiers.",
            errors);

    private static ApiProblemException InvalidAccountDescription(AccountDescriptionError error) =>
        new(
            StatusCodes.Status400BadRequest,
            "The account description is invalid.",
            "Enter a non-empty description without sensitive identifiers.",
            new Dictionary<string, string[]>
            {
                ["description"] = [DescriptionMessage(error)],
            });

    // The submitted text is never repeated: it may hold the identifier being refused.
    private static string DescriptionMessage(AccountDescriptionError error) =>
        error switch
        {
            AccountDescriptionError.Blank => "Enter an account description.",
            AccountDescriptionError.TooLong => "Enter a description of up to 200 characters.",
            AccountDescriptionError.ContainsIdentifier =>
                "Remove account and card numbers from the description.",
            _ => throw new ArgumentOutOfRangeException(nameof(error)),
        };

    private static ApiProblemException AccountNotFound() =>
        new(
            StatusCodes.Status404NotFound,
            "Account not found.",
            "The account does not exist or is not available to this user.");
}

using System.Security.Claims;
using Clutch.API.Application.Accounts;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Shared;

namespace Clutch.API.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/currencies", () =>
            Results.Ok(AccountService.GetCurrencies().Select(CurrencyResponse.FromDomain)))
            .WithTags("Accounts")
            .RequireAuthorization();

        var group = endpoints.MapGroup("/api/accounts")
            .WithTags("Accounts")
            .RequireAuthorization()
            .WithRequestBodyLimit(RequestBodyLimit.SmallJsonRequestBytes);

        group.MapGet("", async (
            ClaimsPrincipal principal,
            AccountService accountService,
            CancellationToken cancellationToken) =>
        {
            var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (ownerUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var accounts = await accountService.GetOwnedAccountsAsync(ownerUserId, cancellationToken);
            return Results.Ok(accounts.Select(AccountResponse.FromDomain));
        });

        group.MapPost("", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            AccountService accountService,
            CancellationToken cancellationToken) =>
        {
            var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (ownerUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var description = body.Text("description");
            var currencyCode = body.Text("currencyCode");
            body.ThrowIfWrongTypes();

            var account = await accountService.CreateAsync(
                ownerUserId,
                description,
                currencyCode,
                cancellationToken);
            return Results.Created(
                $"/api/accounts/{account.Id}",
                AccountResponse.FromDomain(account));
        })
        .Accepts<CreateAccountRequest>("application/json");

        group.MapGet("/{accountId:guid}", async (
            Guid accountId,
            ClaimsPrincipal principal,
            AccountService accountService,
            CancellationToken cancellationToken) =>
        {
            var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (ownerUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var account = await accountService.GetOwnedAsync(ownerUserId, accountId, cancellationToken);
            return account is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Account not found.")
                : Results.Ok(AccountResponse.FromDomain(account));
        });

        group.MapPatch("/{accountId:guid}", async (
            Guid accountId,
            HttpRequest request,
            ClaimsPrincipal principal,
            AccountService accountService,
            CancellationToken cancellationToken) =>
        {
            var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (ownerUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var description = body.Text("description");
            body.ThrowIfWrongTypes();

            var account = await accountService.UpdateDescriptionAsync(
                ownerUserId,
                accountId,
                description,
                cancellationToken);
            return Results.Ok(AccountResponse.FromDomain(account));
        })
        .Accepts<UpdateAccountDescriptionRequest>("application/json");

        group.MapDelete("/{accountId:guid}", async (
            Guid accountId,
            ClaimsPrincipal principal,
            AccountService accountService,
            CancellationToken cancellationToken) =>
        {
            var ownerUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (ownerUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await accountService.DeleteAsync(ownerUserId, accountId, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record CreateAccountRequest(string? Description, string? CurrencyCode);

    private sealed record UpdateAccountDescriptionRequest(string? Description);

    private sealed record AccountResponse(
        Guid Id,
        string Description,
        string CurrencyCode,
        DateTimeOffset? LastSuccessfulImportAtUtc)
    {
        public static AccountResponse FromDomain(Account account) =>
            new(
                account.Id,
                account.Description,
                account.CurrencyCode,
                account.LastSuccessfulImportAtUtc);
    }

    private sealed record CurrencyResponse(
        string Code,
        string Name,
        int MinorUnits,
        IReadOnlyList<CurrencyAmountFormatResponse> AmountFormats)
    {
        public static CurrencyResponse FromDomain(Currency currency) =>
            new(
                currency.Code,
                currency.Name,
                currency.MinorUnits,
                CurrencyAmountFormatRegistry.GetFormats(currency.Code)
                    .Select(CurrencyAmountFormatResponse.FromDomain)
                    .ToArray());
    }

    private sealed record CurrencyAmountFormatResponse(
        string Id,
        string DecimalSeparator,
        string GroupSeparator,
        string Reference,
        string Version)
    {
        public static CurrencyAmountFormatResponse FromDomain(CurrencyAmountFormat format) =>
            new(
                format.Id,
                format.DecimalSeparator,
                format.GroupSeparator,
                format.Reference,
                format.Version);
    }
}

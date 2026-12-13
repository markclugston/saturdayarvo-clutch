using System.Security.Claims;
using Clutch.API.Application.Accounts;
using Clutch.API.Domain.Accounts;

namespace Clutch.API.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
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
            body.ThrowIfWrongTypes();

            var account = await accountService.CreateAsync(
                ownerUserId,
                description,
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
    private sealed record CreateAccountRequest(string? Description);

    private sealed record UpdateAccountDescriptionRequest(string? Description);

    private sealed record AccountResponse(
        Guid Id,
        string Description,
        DateTimeOffset? LastSuccessfulImportAtUtc)
    {
        public static AccountResponse FromDomain(Account account) =>
            new(
                account.Id,
                account.Description,
                account.LastSuccessfulImportAtUtc);
    }
}

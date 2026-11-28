using System.Security.Claims;
using System.Text.Json;
using Clutch.API.Application.AvailableBalances;
using Clutch.API.Domain.Accounts;

namespace Clutch.API.Api.Endpoints;

public static class AvailableBalanceEndpoints
{
    public static IEndpointRouteBuilder MapAvailableBalanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/accounts/{accountId:guid}/available-balances")
            .WithTags("Available Balances")
            .RequireAuthorization();

        group.MapGet("", async (
            Guid accountId,
            ClaimsPrincipal principal,
            AvailableBalanceService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(await service.ListAsync(ownerUserId, accountId, cancellationToken));
        });

        group.MapPost("", async (
            Guid accountId,
            AvailableBalanceRequest request,
            ClaimsPrincipal principal,
            AvailableBalanceService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var created = await service.CreateAsync(
                ownerUserId,
                accountId,
                ToCandidate(request),
                cancellationToken);
            return Results.Created($"/api/accounts/{accountId}/available-balances/{created.Id}", created);
        });

        group.MapDelete("/{availableBalanceId:guid}", async (
            Guid accountId,
            Guid availableBalanceId,
            ClaimsPrincipal principal,
            AvailableBalanceService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await service.DeleteAsync(ownerUserId, accountId, availableBalanceId, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static AvailableBalanceCandidate ToCandidate(AvailableBalanceRequest request) =>
        new(
            request.BalanceDate is { ValueKind: JsonValueKind.String } date ? date.GetString() : null,
            AssetEndpoints.ToDecimal(request.Amount));
}

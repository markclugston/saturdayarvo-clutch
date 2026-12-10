using System.Security.Claims;
using Clutch.API.Application.Dashboard;

namespace Clutch.API.Api.Endpoints;

public static class BalanceSheetEndpoints
{
    public static IEndpointRouteBuilder MapBalanceSheetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/balance-sheet")
            .WithTags("Balance Sheet")
            .RequireAuthorization();

        // asOf is bound as text so one that is not a date gets a 400 naming it.
        group.MapGet("/", async (
            string? asOf,
            ClaimsPrincipal principal,
            BalanceSheetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(await service.GetAsync(ownerUserId, asOf, cancellationToken));
        });

        return endpoints;
    }
}

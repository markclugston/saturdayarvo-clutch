using System.Security.Claims;
using Clutch.API.Application.Dashboard;

namespace Clutch.API.Api.Endpoints;

public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dashboard")
            .WithTags("Dashboard")
            .RequireAuthorization();

        // asOf is bound as text so one that is not a date gets a 400 naming it.
        group.MapGet("/cash-at-bank-delta", async (
            string? asOf,
            ClaimsPrincipal principal,
            CashAtBankDeltaService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(await service.GetAsync(ownerUserId, asOf, cancellationToken));
        });

        group.MapGet("/properties", async (
            string? asOf,
            ClaimsPrincipal principal,
            PropertiesService service,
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

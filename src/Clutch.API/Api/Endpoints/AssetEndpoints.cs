using System.Security.Claims;
using Clutch.API.Application.Assets;
using Clutch.API.Domain.Assets;

namespace Clutch.API.Api.Endpoints;

public static class AssetEndpoints
{
    public const int MaximumRequestBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapAssetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/assets")
            .WithTags("Assets")
            .RequireAuthorization()
            .WithRequestBodyLimit(MaximumRequestBytes);

        group.MapGet("", async (
            ClaimsPrincipal principal,
            AssetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(await service.ListAsync(ownerUserId, cancellationToken));
        });

        group.MapPost("", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            AssetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var (candidate, _) = await ReadRequestAsync(request, withRules: false, cancellationToken);
            var asset = await service.CreateAsync(ownerUserId, candidate, cancellationToken);
            return Results.Created($"/api/assets/{asset.Id}", asset);
        })
        .Accepts<AssetRequest>("application/json");

        group.MapPut("/{id:guid}", async (
            Guid id,
            HttpRequest request,
            ClaimsPrincipal principal,
            AssetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var (candidate, editId) = await ReadRequestAsync(request, withRules: true, cancellationToken);
            var asset = await service.SaveAsync(
                ownerUserId,
                id,
                ParseId(editId),
                candidate,
                cancellationToken);
            return Results.Ok(asset);
        })
        .Accepts<AssetRequest>("application/json");

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal principal,
            AssetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await service.DeleteAsync(ownerUserId, id, cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/edits", async (
            Guid id,
            ClaimsPrincipal principal,
            AssetEditService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var result = await service.AcquireAsync(ownerUserId, id, cancellationToken);
            if (result.Lease is { } lease)
            {
                return Results.Created($"/api/assets/{id}/edits/{lease.EditId}", lease);
            }

            // The blocking edit travels with the problem, so the page can offer to end it.
            return Results.Problem(
                title: "This asset is being edited in another session.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    ["errors"] = new Dictionary<string, string[]> { ["code"] = ["AssetEditActive"] },
                    ["editStatus"] = result.Blocked,
                });
        });

        group.MapGet("/{id:guid}/edit-status", async (
            Guid id,
            string? editId,
            ClaimsPrincipal principal,
            HttpContext context,
            AssetEditService service,
            CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var watched = ParseId(editId);
            if (editId is not null && watched is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["editId"] = ["Provide a valid edit id"],
                });
            }

            return Results.Ok(await service.GetStatusAsync(ownerUserId, id, watched, cancellationToken));
        });

        group.MapDelete("/{id:guid}/edits/{editId:guid}", async (
            Guid id,
            Guid editId,
            ClaimsPrincipal principal,
            AssetEditService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await service.ReleaseAsync(ownerUserId, id, editId, cancellationToken);
            return Results.NoContent();
        });

        group.MapDelete("/{id:guid}/active-edit", async (
            Guid id,
            string? editId,
            ClaimsPrincipal principal,
            AssetEditService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var target = ParseId(editId) ?? throw AssetProblems.TargetRequired();
            await service.EndAsync(ownerUserId, id, target, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static Guid? ParseId(string? value) =>
        Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;

    /// <summary>
    /// The asset in the body and the edit id sent with it, once every value has the right type.
    /// </summary>
    private static async Task<(AssetCandidate Candidate, string? EditId)> ReadRequestAsync(
        HttpRequest request,
        bool withRules,
        CancellationToken cancellationToken)
    {
        var body = await JsonBody.ReadAsync(request, cancellationToken);
        var candidate = new AssetCandidate(
            body.Text("name"),
            body.Text("description"),
            body.Text("currencyCode"),
            body.List(
                "valuations",
                item => new ValuationCandidate(
                    item?.Text("id"),
                    item?.Number("value"),
                    item?.Text("valuationDate"))) ?? [],
            // A new asset has no cash flow rules, so a create does not read them.
            withRules
                ? new CashFlowRulesCandidate(
                    body.List(
                        "incomeAccounts",
                        item => item is null
                            ? null
                            : new IncomeAccountCandidate(
                                item.Text("accountId"),
                                item.TextList("descriptions") ?? [])) ?? [],
                    body.List(
                        "expenseAccounts",
                        item => item is null
                            ? null
                            : new ExpenseAccountCandidate(
                                item.Text("accountId"),
                                item.TextList("descriptions") ?? [])) ?? [])
                : null);
        var editId = body.Text("editId");
        body.ThrowIfWrongTypes();
        return (candidate, editId);
    }

    // The body's shape, for the API description; ReadRequestAsync reads it.
    private sealed record AssetRequest(
        string? Name,
        string? Description,
        string? CurrencyCode,
        List<ValuationRequest?>? Valuations,
        string? EditId,
        // Read on PUT only.
        List<IncomeAccountRequest?>? IncomeAccounts,
        List<ExpenseAccountRequest?>? ExpenseAccounts);

    private sealed record IncomeAccountRequest(string? AccountId, List<string?>? Descriptions);

    private sealed record ExpenseAccountRequest(string? AccountId, List<string?>? Descriptions);

    private sealed record ValuationRequest(string? Id, decimal? Value, string? ValuationDate);
}

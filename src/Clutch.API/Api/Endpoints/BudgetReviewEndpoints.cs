using System.Security.Claims;
using Clutch.API.Application.Budget;

namespace Clutch.API.Api.Endpoints;

public static class BudgetReviewEndpoints
{
    public static IEndpointRouteBuilder MapBudgetReviewEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/budget-review")
            .WithTags("Budget")
            .RequireAuthorization()
            .WithRequestBodyLimit(RequestBodyLimit.SmallJsonRequestBytes);

        // month is bound as text so one that is not a month gets a 400 naming it.
        group.MapGet("", async (
            string? month,
            ClaimsPrincipal principal,
            BudgetReviewService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(await service.GetMonthAsync(ownerUserId, month, cancellationToken));
        });

        group.MapGet("/transactions", async (
            string? month,
            string? category,
            ClaimsPrincipal principal,
            BudgetReviewService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var items = await service.GetTransactionsAsync(ownerUserId, month, category, cancellationToken);
            return Results.Ok(new TransactionListResponse(items));
        });

        group.MapPut("/allocations", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            AllocationService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var texts = body.TextList("transactionIds");
            var categoryId = body.Identifier("categoryId");
            body.ThrowIfWrongTypes();

            List<Guid>? ids = null;
            if (texts is not null)
            {
                ids = new List<Guid>(texts.Count);
                var wrong = new Dictionary<string, string[]>();
                for (var index = 0; index < texts.Count; index++)
                {
                    if (Guid.TryParseExact(texts[index], "D", out var id))
                    {
                        ids.Add(id);
                    }
                    else
                    {
                        wrong[$"transactionIds[{index}]"] = ["Enter text."];
                    }
                }

                if (wrong.Count > 0)
                {
                    throw new Api.ProblemDetails.ApiProblemException(
                        StatusCodes.Status400BadRequest,
                        "The request has values of the wrong kind.",
                        "Correct the named values and try again.",
                        wrong);
                }
            }

            var result = await service.AllocateAsync(ownerUserId, ids, categoryId, cancellationToken);
            return Results.Ok(new AllocationResponse(result.Changed, result.Unchanged));
        })
        .WithRequestBodyLimit(RequestBodyLimit.AllocationRequestBytes)
        .Accepts<AllocationRequest>("application/json");

        group.MapPut("/budgets/{categoryId:guid}", async (
            Guid categoryId,
            HttpRequest request,
            ClaimsPrincipal principal,
            CategoryBudgetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var amount = body.Text("amount");
            body.ThrowIfWrongTypes();

            var result = await service.SetAsync(ownerUserId, categoryId, amount, cancellationToken);
            return Results.Ok(new BudgetResponse(result.CategoryId, result.Amount));
        })
        .Accepts<BudgetRequest>("application/json");

        group.MapDelete("/budgets/{categoryId:guid}", async (
            Guid categoryId,
            ClaimsPrincipal principal,
            CategoryBudgetService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await service.ClearAsync(ownerUserId, categoryId, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record AllocationRequest(IReadOnlyList<Guid>? TransactionIds, Guid? CategoryId);

    private sealed record BudgetRequest(string? Amount);

    private sealed record TransactionListResponse(IReadOnlyList<BudgetTransactionItem> Items);

    private sealed record AllocationResponse(int Changed, int Unchanged);

    private sealed record BudgetResponse(Guid CategoryId, string Amount);
}

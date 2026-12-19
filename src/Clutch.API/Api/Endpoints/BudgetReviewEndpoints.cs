using System.Security.Claims;
using Clutch.API.Application.Budget;
using Clutch.API.Application.Categorisation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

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

        group.MapGet("/events", async (
            HttpContext context,
            ClaimsPrincipal principal,
            BudgetEventsHub hub,
            TimeProvider timeProvider,
            IHostApplicationLifetime lifetime) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                await Results.Problem(statusCode: StatusCodes.Status401Unauthorized).ExecuteAsync(context);
                return;
            }

            // The stream must not outlive the sign-in that opened it (SEC-001).
            var signIn = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            await BudgetEventStream.WriteAsync(
                context,
                ownerUserId,
                signIn.Properties?.ExpiresUtc,
                hub,
                timeProvider,
                lifetime.ApplicationStopping);
        });

        // The caller's own full relearn: status, start and cancel (075 contracts/api.md). No body or query.
        group.MapGet("/relearn", async (
            ClaimsPrincipal principal,
            RelearnService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return await service.GetAsync(ownerUserId, cancellationToken) is { } status
                ? Results.Ok(status)
                : Results.NoContent();
        });

        group.MapPost("/relearn", async (
            ClaimsPrincipal principal,
            RelearnService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Json(await service.StartAsync(ownerUserId, cancellationToken), statusCode: StatusCodes.Status202Accepted);
        });

        group.MapPost("/relearn/cancel", async (
            ClaimsPrincipal principal,
            RelearnService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            return await service.CancelAsync(ownerUserId, cancellationToken) is { } status
                ? Results.Json(status, statusCode: StatusCodes.Status202Accepted)
                : throw new Api.ProblemDetails.ApiProblemException(
                    StatusCodes.Status409Conflict,
                    "No Relearn In Progress",
                    "There is no relearn to cancel.");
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

        group.MapPost("/notes", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            TransactionNoteService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var transactionId = body.Identifier("transactionId");
            var coverage = body.Text("coverage");
            var text = body.Text("text");
            body.ThrowIfWrongTypes();

            var note = await service.AddAsync(ownerUserId, transactionId, coverage, text, cancellationToken);
            return Results.Json(note, statusCode: StatusCodes.Status201Created);
        })
        .Accepts<NoteRequest>("application/json");

        group.MapPut("/notes/{noteId:guid}", async (
            Guid noteId,
            HttpRequest request,
            ClaimsPrincipal principal,
            TransactionNoteService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var text = body.Text("text");
            var version = body.WholeNumber("version");
            body.ThrowIfWrongTypes();

            var note = await service.SaveAsync(ownerUserId, noteId, text, version, cancellationToken);
            return note is null ? Results.NoContent() : Results.Ok(note);
        })
        .Accepts<NoteEditRequest>("application/json");

        return endpoints;
    }

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record AllocationRequest(IReadOnlyList<Guid>? TransactionIds, Guid? CategoryId);

    private sealed record BudgetRequest(string? Amount);

    private sealed record NoteRequest(Guid? TransactionId, string? Coverage, string? Text);

    private sealed record NoteEditRequest(string? Text, int? Version);

    private sealed record TransactionListResponse(IReadOnlyList<BudgetTransactionItem> Items);

    private sealed record AllocationResponse(int Changed, int Unchanged);

    private sealed record BudgetResponse(Guid CategoryId, string Amount);
}

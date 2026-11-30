using System.Globalization;
using System.Security.Claims;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Mortgages;
using Clutch.API.Domain.Mortgages;

namespace Clutch.API.Api.Endpoints;

public static class MortgageEndpoints
{
    public const int MaximumRequestBytes = 32 * 1024;

    public static IEndpointRouteBuilder MapMortgageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/mortgages")
            .WithTags("Mortgages")
            .RequireAuthorization()
            .WithRequestBodyLimit(MaximumRequestBytes);

        group.MapGet("", async (
            ClaimsPrincipal principal,
            MortgageService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var mortgages = await service.ListAsync(ownerUserId, cancellationToken);
            return Results.Ok(mortgages.Select(MortgageResponse.From));
        });

        group.MapGet("/period-balances", async (
            string? accountId,
            string? disbursalDate,
            string? frequency,
            string? duration,
            ClaimsPrincipal principal,
            PeriodBalanceService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            if (!Guid.TryParse(accountId, out var id) || id == Guid.Empty)
            {
                throw new ApiProblemException(
                    StatusCodes.Status400BadRequest,
                    "The period balance request is invalid.",
                    "Correct the highlighted fields and try again.",
                    new Dictionary<string, string[]> { ["accountId"] = [MortgageValidator.AccountIdMessage] });
            }

            var result = await service.GetAsync(
                ownerUserId, id, disbursalDate, frequency, duration, cancellationToken);
            return Results.Ok(result);
        });

        group.MapPost("", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            MortgageService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var (candidate, _) = await ReadRequestAsync(request, cancellationToken);
            var mortgage = await service.CreateAsync(ownerUserId, candidate, cancellationToken);
            return Results.Created($"/api/mortgages/{mortgage.Id}", MortgageResponse.From(mortgage));
        })
        .Accepts<MortgageRequest>("application/json");

        group.MapPut("/{id:guid}", async (
            Guid id,
            HttpRequest request,
            ClaimsPrincipal principal,
            MortgageService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var (candidate, sentVersion) = await ReadRequestAsync(request, cancellationToken);
            if (sentVersion is not { } version)
            {
                throw MissingVersion();
            }

            var mortgage = await service.UpdateAsync(
                ownerUserId,
                id,
                version,
                candidate,
                cancellationToken);
            return Results.Ok(MortgageResponse.From(mortgage));
        })
        .Accepts<MortgageRequest>("application/json");

        group.MapDelete("/{id:guid}", async (
            Guid id,
            string? version,
            ClaimsPrincipal principal,
            MortgageService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            if (QueryValue.WholeNumber(version, "version") is not { } expectedVersion)
            {
                throw MissingVersion();
            }

            await service.DeleteAsync(ownerUserId, id, expectedVersion, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static ApiProblemException MissingVersion() =>
        new(
            StatusCodes.Status400BadRequest,
            "The mortgage version is required.",
            "Provide the version of the mortgage you are changing.",
            new Dictionary<string, string[]> { ["version"] = ["Provide the mortgage version"] });

    /// <summary>
    /// The mortgage in the body and the version sent with it, once every value has the right type.
    /// </summary>
    private static async Task<(MortgageCandidate Candidate, int? Version)> ReadRequestAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var body = await JsonBody.ReadAsync(request, cancellationToken);
        var candidate = new MortgageCandidate(
            body.Text("name"),
            body.Number("openingBalance"),
            body.Number("duration"),
            body.Text("disbursalDate"),
            body.Text("paymentFrequency"),
            body.List(
                "interestRateChanges",
                change => new RateChangeCandidate(
                    change?.Number("newInterestRate"),
                    change?.Text("effectiveDate"))) ?? [],
            body.Text("accountId"));
        var version = body.WholeNumber("version");
        body.ThrowIfWrongTypes();
        return (candidate, version);
    }

    // The body's shape, for the API description; ReadRequestAsync reads it.
    private sealed record MortgageRequest(
        string? Name,
        decimal? OpeningBalance,
        decimal? Duration,
        string? DisbursalDate,
        string? PaymentFrequency,
        List<RateChangeRequest?>? InterestRateChanges,
        int? Version,
        string? AccountId);

    private sealed record RateChangeRequest(decimal? NewInterestRate, string? EffectiveDate);

    private sealed record InterestRateChangeResponse(decimal NewInterestRate, string EffectiveDate);

    private sealed record MortgageResponse(
        Guid Id,
        string Name,
        decimal OpeningBalance,
        int Duration,
        string DisbursalDate,
        string PaymentFrequency,
        List<InterestRateChangeResponse> InterestRateChanges,
        int Version,
        Guid? AccountId)
    {
        public static MortgageResponse From(Mortgage mortgage) =>
            new(
                mortgage.Id,
                mortgage.Name,
                mortgage.OpeningBalance,
                mortgage.Duration,
                FormatDate(mortgage.DisbursalDate),
                mortgage.PaymentFrequency.ToString(),
                mortgage.InterestRateChanges
                    .OrderBy(change => change.EffectiveDate)
                    .Select(change => new InterestRateChangeResponse(
                        change.NewInterestRate,
                        FormatDate(change.EffectiveDate)))
                    .ToList(),
                mortgage.Version,
                mortgage.AccountId);
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

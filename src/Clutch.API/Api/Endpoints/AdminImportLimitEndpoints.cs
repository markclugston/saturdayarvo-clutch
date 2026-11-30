using System.Security.Claims;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Identity;

namespace Clutch.API.Api.Endpoints;

public static class AdminImportLimitEndpoints
{
    public static IEndpointRouteBuilder MapAdminImportLimitEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/import-limits")
            .WithTags("Administration")
            .RequireAuthorization(policy =>
                policy.RequireRole(AdminBootstrapper.AdministratorRole))
            .WithRequestBodyLimit(RequestBodyLimit.SmallJsonRequestBytes);

        group.MapGet("", async (
            ImportLimitSettingsService settingsService,
            CancellationToken cancellationToken) =>
        {
            var limits = await settingsService.GetAsync(cancellationToken);
            return Results.Ok(ImportLimitsResponse.FromDomain(limits));
        });

        // The body is read here rather than bound, so a value that is missing, not a whole number
        // or too large to store gets a 400 naming its field instead of a framework binding error.
        group.MapPut("", async Task<IResult> (
            HttpRequest request,
            ClaimsPrincipal principal,
            ImportLimitSettingsService settingsService,
            CancellationToken cancellationToken) =>
        {
            var administratorUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (administratorUserId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var (limits, unread) = await ReadLimitsAsync(request, cancellationToken);
            if (unread.Count > 0)
            {
                throw Invalid(limits, unread);
            }

            var updated = await settingsService.UpdateAsync(
                limits,
                administratorUserId,
                cancellationToken);
            return Results.Ok(ImportLimitsResponse.FromDomain(updated));
        })
        // "*/*" lets another content type reach the handler for the same field errors; without it,
        // routing answers 415 with no field named.
        .Accepts<ImportLimitsRequest>("application/json", "*/*");

        return endpoints;
    }

    // The real body is about 120 bytes. Reading at most this many keeps an oversized body from
    // being buffered and parsed; anything larger is invalid.
    private const int MaxBodyBytes = 1024;

    private const string UnreadMessage = "Value must be a whole number from 1 to 2147483647.";

    /// <summary>
    /// Returns the limits in the body and the error keys of the fields that held no storable whole
    /// number. Such a field is zero in the returned limits.
    /// </summary>
    private static async Task<(ImportLimits Limits, IReadOnlyList<string> Unread)> ReadLimitsAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var body = await JsonBody.TryReadAsync(request, MaxBodyBytes, cancellationToken);
        var unread = new List<string>();

        int Read(string key)
        {
            if (body?.WholeNumber(key) is { } value)
            {
                return value;
            }

            unread.Add(key);
            return 0;
        }

        var limits = new ImportLimits(
            Read(nameof(ImportLimits.MaxFileSizeBytes)),
            Read(nameof(ImportLimits.MaxRowsPerImport)),
            Read(nameof(ImportLimits.MaxImportAttemptsPerUserPerMinute)));
        return (limits, unread);
    }

    /// <summary>One entry per failing field: unreadable ones, then those the domain rejects.</summary>
    private static ApiProblemException Invalid(ImportLimits limits, IReadOnlyList<string> unread)
    {
        var errors = new Dictionary<string, string[]>(limits.Validate());
        foreach (var key in unread)
        {
            errors[key] = [UnreadMessage];
        }

        return ImportLimitSettingsService.Invalid(errors);
    }

    private sealed record ImportLimitsRequest(
        int MaxFileSizeBytes,
        int MaxRowsPerImport,
        int MaxImportAttemptsPerUserPerMinute);

    private sealed record ImportLimitsResponse(
        int MaxFileSizeBytes,
        int MaxRowsPerImport,
        int MaxImportAttemptsPerUserPerMinute)
    {
        public static ImportLimitsResponse FromDomain(ImportLimits limits) =>
            new(
                limits.MaxFileSizeBytes,
                limits.MaxRowsPerImport,
                limits.MaxImportAttemptsPerUserPerMinute);
    }
}

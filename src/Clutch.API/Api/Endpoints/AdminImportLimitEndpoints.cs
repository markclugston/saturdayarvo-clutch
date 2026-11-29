using System.Security.Claims;
using System.Text.Json;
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
        var properties = await ReadPropertiesAsync(request, cancellationToken);
        var unread = new List<string>();

        int Read(string key)
        {
            if (properties is not null
                && properties.TryGetValue(key, out var property)
                && property.ValueKind == JsonValueKind.Number
                && property.TryGetInt32(out var value))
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

    /// <summary>
    /// Returns the properties of a body that is a small JSON object, otherwise null. Names match
    /// case-insensitively and the last of any repeated name wins, as they did when bound.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, JsonElement>?> ReadPropertiesAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return null;
        }

        var buffer = new byte[MaxBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(
            buffer,
            buffer.Length,
            throwOnEndOfStream: false,
            cancellationToken);
        if (length > MaxBodyBytes)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(buffer.AsMemory(0, length));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                properties[property.Name] = property.Value.Clone();
            }

            return properties;
        }
        // Reading a name that is not valid text (a lone surrogate, or bad UTF-8) throws
        // InvalidOperationException rather than JsonException.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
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

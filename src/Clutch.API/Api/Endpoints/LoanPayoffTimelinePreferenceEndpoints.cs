using System.Security.Claims;
using System.Text.Json;
using Clutch.API.Application.Preferences;
using Clutch.API.Domain.Preferences;

namespace Clutch.API.Api.Endpoints;

public static class LoanPayoffTimelinePreferenceEndpoints
{
    // The real body is under 100 bytes. Reading at most this many keeps an oversized body from
    // being buffered and parsed; anything larger is invalid.
    private const int MaxBodyBytes = 1024;

    // Largest integer a JavaScript number holds exactly (2^53 - 1).
    private const long MaxClientSequence = 9_007_199_254_740_991;

    public static IEndpointRouteBuilder MapLoanPayoffTimelinePreferenceEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/preferences/loan-payoff-timeline")
            .WithTags("Preferences")
            .RequireAuthorization();

        group.MapGet("", async (
            ClaimsPrincipal principal,
            LoanPayoffTimelinePreferenceService service,
            CancellationToken cancellationToken) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var view = await service.GetAsync(userId, cancellationToken);
            return Results.Ok(new LoanPayoffTimelinePreferenceResponse(view.ToString()));
        });

        // The body is read here rather than bound, so any malformed field gets the contract 400
        // and the `invalid` outcome instead of a framework binding error.
        group.MapPut("", async Task<IResult> (
            HttpRequest request,
            ClaimsPrincipal principal,
            LoanPayoffTimelinePreferenceService service,
            CancellationToken cancellationToken) =>
        {
            var started = PreferenceMetrics.Start();
            var (save, errors) = await ReadSaveAsync(request, cancellationToken);
            if (save is null)
            {
                PreferenceMetrics.RecordLoanPayoffTimelineSave("invalid", started);
                return Results.ValidationProblem(
                    errors,
                    title: "The Amortization Schedule view is invalid.",
                    detail: "Choose Burndown or Schedule.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var saved = await service.SaveAsync(
                userId,
                save.View,
                save.ClientId,
                save.ClientSequence,
                cancellationToken);
            return Results.Ok(new LoanPayoffTimelinePreferenceResponse(saved.ToString()));
        })
        .Accepts<LoanPayoffTimelinePreferenceRequest>("application/json");

        return endpoints;
    }

    /// <summary>
    /// Returns the validated save, or null with an error for each missing or invalid field. A body
    /// that cannot be read fails every field.
    /// </summary>
    private static async Task<(ValidSave? Save, Dictionary<string, string[]> Errors)> ReadSaveAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return Validate(null, null, null);
        }

        var buffer = new byte[MaxBodyBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(
            buffer,
            buffer.Length,
            throwOnEndOfStream: false,
            cancellationToken);
        if (length > MaxBodyBytes)
        {
            return Validate(null, null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(buffer.AsMemory(0, length));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Validate(null, null, null);
            }

            // Property names match case-insensitively, as the web JSON defaults do when bound.
            JsonElement? view = null;
            JsonElement? clientId = null;
            JsonElement? clientSequence = null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(property.Name, "view", StringComparison.OrdinalIgnoreCase))
                {
                    view = property.Value;
                }
                else if (string.Equals(property.Name, "clientId", StringComparison.OrdinalIgnoreCase))
                {
                    clientId = property.Value;
                }
                else if (string.Equals(property.Name, "clientSequence", StringComparison.OrdinalIgnoreCase))
                {
                    clientSequence = property.Value;
                }
            }

            return Validate(view, clientId, clientSequence);
        }
        // Reading a name that is not valid text (a lone surrogate, or bad UTF-8) throws
        // InvalidOperationException rather than JsonException.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return Validate(null, null, null);
        }
    }

    private static (ValidSave? Save, Dictionary<string, string[]> Errors) Validate(
        JsonElement? view,
        JsonElement? clientId,
        JsonElement? clientSequence)
    {
        var errors = new Dictionary<string, string[]>();
        if (!TryParseView(view, out var parsedView))
        {
            errors["view"] = ["Choose Burndown or Schedule."];
        }

        if (!TryParseClientId(clientId, out var parsedClientId))
        {
            errors["clientId"] = ["Provide a non-zero UUID in the 8-4-4-4-12 format."];
        }

        if (!TryParseClientSequence(clientSequence, out var parsedSequence))
        {
            errors["clientSequence"] = [$"Provide a whole number from 1 to {MaxClientSequence}."];
        }

        var save = errors.Count == 0
            ? new ValidSave(parsedView, parsedClientId, parsedSequence)
            : null;
        return (save, errors);
    }

    private static bool TryParseView(JsonElement? element, out LoanPayoffTimelineView view)
    {
        var value = ReadText(element);
        view = value == "Schedule" ? LoanPayoffTimelineView.Schedule : LoanPayoffTimelineView.Burndown;
        return value is "Burndown" or "Schedule";
    }

    private static bool TryParseClientId(JsonElement? element, out Guid clientId) =>
        Guid.TryParseExact(ReadText(element), "D", out clientId) && clientId != Guid.Empty;

    /// <summary>Null when the value is not a string, or cannot be decoded as text.</summary>
    private static string? ReadText(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.String } text)
        {
            return null;
        }

        try
        {
            return text.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool TryParseClientSequence(JsonElement? element, out long clientSequence)
    {
        clientSequence = 0;
        return element is { ValueKind: JsonValueKind.Number } number
            && number.TryGetInt64(out clientSequence)
            && clientSequence is >= 1 and <= MaxClientSequence;
    }

    private sealed record ValidSave(LoanPayoffTimelineView View, Guid ClientId, long ClientSequence);

    private sealed record LoanPayoffTimelinePreferenceRequest(
        string? View,
        Guid? ClientId,
        long? ClientSequence);

    private sealed record LoanPayoffTimelinePreferenceResponse(string View);
}

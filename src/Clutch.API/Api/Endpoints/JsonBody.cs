using System.Text.Json;
using Clutch.API.Api.ProblemDetails;
using Microsoft.AspNetCore.Http.Metadata;

namespace Clutch.API.Api.Endpoints;

/// <summary>
/// A JSON object request body, read value by value instead of bound, so a value of the wrong JSON
/// type gets a 400 naming its field. A missing or null value is read as null and is left to the
/// validators. Property names match case-insensitively and the last of any repeated name wins.
/// </summary>
public sealed class JsonBody
{
    internal const string TextMessage = "Enter text.";
    internal const string WholeNumberMessage = "Enter a whole number.";
    private const string NumberMessage = "Enter a number.";
    private const string BooleanMessage = "Enter true or false.";
    private const string ListMessage = "Enter a list.";
    private const string ItemMessage = "Enter an item.";

    private readonly IReadOnlyDictionary<string, JsonElement> _properties;
    private readonly Dictionary<string, string[]> _wrongTypes;
    private readonly string _prefix;

    private JsonBody(
        IReadOnlyDictionary<string, JsonElement> properties,
        Dictionary<string, string[]> wrongTypes,
        string prefix)
    {
        _properties = properties;
        _wrongTypes = wrongTypes;
        _prefix = prefix;
    }

    /// <summary>Whether any value read so far, including in list items, had the wrong type.</summary>
    public bool HasWrongTypes => _wrongTypes.Count > 0;

    /// <summary>
    /// Reads the body up to the endpoint's declared limit. A body that is not a JSON object gets a
    /// 400 naming no field, and one that is not sent as JSON a 415.
    /// </summary>
    public static async Task<JsonBody> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            throw Unreadable(StatusCodes.Status415UnsupportedMediaType);
        }

        var maximumBytes = request.HttpContext.GetEndpoint()?.Metadata
            .GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize
            ?? RequestBodyLimit.SmallJsonRequestBytes;
        ReadOnlyMemory<byte>? bytes;
        try
        {
            bytes = await ReadBytesAsync(request, (int)maximumBytes, cancellationToken);
        }
        // Cut off in transit: the server's own status (such as 408) where it gives one.
        catch (IOException exception)
        {
            throw Unreadable((exception as BadHttpRequestException)?.StatusCode
                ?? StatusCodes.Status400BadRequest);
        }

        if (bytes is not { } json)
        {
            throw Unreadable(StatusCodes.Status400BadRequest);
        }

        // A byte order mark is allowed, as it was when the body was bound.
        if (json.Span.StartsWith("﻿"u8))
        {
            json = json[3..];
        }

        return Parse(json) ?? throw Unreadable(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Returns the body when it is a JSON object, sent as JSON, of at most
    /// <paramref name="maximumBytes"/>; otherwise null.
    /// </summary>
    public static async Task<JsonBody?> TryReadAsync(
        HttpRequest request,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return null;
        }

        var bytes = await ReadBytesAsync(request, maximumBytes, cancellationToken);
        return bytes is { } json ? Parse(json) : null;
    }

    public string? Text(string name)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            return Wrong<string>(name, TextMessage);
        }

        return String(value);
    }

    /// <summary>An id sent as text, in the hyphenated form binding accepted.</summary>
    public Guid? Identifier(string name)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        if (Guid.TryParseExact(text, "D", out var id))
        {
            return id;
        }

        _wrongTypes[Key(name)] = [TextMessage];
        return null;
    }

    /// <summary>A number that can be stored: one too large or too small for decimal is wrong.</summary>
    public decimal? Number(string name)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var number)
            // Too small for decimal rounds to zero.
            && (number != 0 || IsWrittenAsZero(value.GetRawText()))
                ? number
                : WrongValue<decimal>(name, NumberMessage);
    }

    public int? WholeNumber(string name)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : WrongValue<int>(name, WholeNumberMessage);
    }

    public bool? Boolean(string name)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        return value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : WrongValue<bool>(name, BooleanMessage);
    }

    /// <summary>
    /// Reads a list of objects, giving <paramref name="readItem"/> null for a null item. An item of
    /// any other type is named and also read as null.
    /// </summary>
    public IReadOnlyList<T>? List<T>(string name, Func<JsonBody?, T> readItem)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return Wrong<IReadOnlyList<T>>(name, ListMessage);
        }

        var items = new List<T>(value.GetArrayLength());
        foreach (var element in value.EnumerateArray())
        {
            var path = $"{Key(name)}[{items.Count}]";
            JsonBody? item = null;
            if (element.ValueKind == JsonValueKind.Object)
            {
                item = new JsonBody(
                    Properties(element) ?? throw Unreadable(StatusCodes.Status400BadRequest),
                    _wrongTypes,
                    $"{path}.");
            }
            else if (element.ValueKind != JsonValueKind.Null)
            {
                _wrongTypes[path] = [ItemMessage];
            }

            items.Add(readItem(item));
        }

        return items;
    }

    /// <summary>
    /// Reads a list of text values. A null item is read as null and is left to the validators; an
    /// item of any other type is named and also read as null.
    /// </summary>
    public IReadOnlyList<string?>? TextList(string name)
    {
        if (!TryGet(name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return Wrong<IReadOnlyList<string?>>(name, ListMessage);
        }

        var items = new List<string?>(value.GetArrayLength());
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                _wrongTypes[$"{Key(name)}[{items.Count}]"] = [TextMessage];
            }

            items.Add(element.ValueKind == JsonValueKind.String ? String(element) : null);
        }

        return items;
    }

    /// <summary>
    /// Call once every value has been read: a 400 naming each wrong-typed one, before any domain
    /// rule is checked.
    /// </summary>
    public void ThrowIfWrongTypes()
    {
        if (HasWrongTypes)
        {
            throw WrongKinds(_wrongTypes);
        }
    }

    /// <summary>The same 400 for one value read from elsewhere in the request.</summary>
    internal static ApiProblemException WrongKind(string name, string message) =>
        WrongKinds(new Dictionary<string, string[]> { [name] = [message] });

    private static ApiProblemException WrongKinds(IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The request has values of the wrong kind.",
            "Correct the named values and try again.",
            errors);

    // Null when the body is longer than the limit. No more than one byte past it is read.
    private static async Task<ReadOnlyMemory<byte>?> ReadBytesAsync(
        HttpRequest request,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[maximumBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(
            buffer,
            buffer.Length,
            throwOnEndOfStream: false,
            cancellationToken);
        return length > maximumBytes ? null : buffer.AsMemory(0, length);
    }

    private static JsonBody? Parse(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return Properties(document.RootElement.Clone()) is { } properties
                ? new JsonBody(properties, [], string.Empty)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Null when a name is not valid text (a lone surrogate, or bad UTF-8), which throws
    // InvalidOperationException rather than JsonException.
    private static Dictionary<string, JsonElement>? Properties(JsonElement element)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var property in element.EnumerateObject())
            {
                properties[property.Name] = property.Value;
            }
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        return properties;
    }

    private static bool IsWrittenAsZero(string number)
    {
        var exponent = number.AsSpan().IndexOfAny('e', 'E');
        var digits = exponent < 0 ? number.AsSpan() : number.AsSpan(0, exponent);
        return digits.IndexOfAnyInRange('1', '9') < 0;
    }

    private static ApiProblemException Unreadable(int statusCode) =>
        new(statusCode, "The request body is invalid.", "Send a JSON object.");

    private static string? String(JsonElement value)
    {
        try
        {
            return value.GetString();
        }
        // A lone surrogate or bad UTF-8 makes the body invalid text rather than one wrong value.
        catch (InvalidOperationException)
        {
            throw Unreadable(StatusCodes.Status400BadRequest);
        }
    }

    private bool TryGet(string name, out JsonElement value) =>
        _properties.TryGetValue(name, out value) && value.ValueKind != JsonValueKind.Null;

    private string Key(string name) => _prefix + name;

    private T? Wrong<T>(string name, string message)
        where T : class
    {
        _wrongTypes[Key(name)] = [message];
        return null;
    }

    private T? WrongValue<T>(string name, string message)
        where T : struct
    {
        _wrongTypes[Key(name)] = [message];
        return null;
    }
}

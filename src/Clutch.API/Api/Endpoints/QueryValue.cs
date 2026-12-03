using System.Globalization;

namespace Clutch.API.Api.Endpoints;

/// <summary>
/// A query value read from its text instead of bound, so one of the wrong kind gets a 400 naming
/// it, worded as <see cref="JsonBody"/> words a body value. An absent or empty value is null.
/// </summary>
public static class QueryValue
{
    public static int? WholeNumber(string? value, string name)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw JsonBody.WrongKind(name, JsonBody.WholeNumberMessage);
    }

    /// <summary>A date, which is sent as yyyy-MM-dd text.</summary>
    public static DateOnly? Date(string? value, string name)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw JsonBody.WrongKind(name, "Enter a valid date");
    }

    /// <summary>An id, which is sent as text.</summary>
    public static Guid? Identifier(string? value, string name)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return Guid.TryParse(value, out var id)
            ? id
            : throw JsonBody.WrongKind(name, JsonBody.TextMessage);
    }
}

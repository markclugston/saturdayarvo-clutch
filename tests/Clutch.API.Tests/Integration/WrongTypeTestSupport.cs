using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration;

/// <summary>
/// Sends raw bodies and checks the answers of
/// specs/038-close-validation-gaps/contracts/validation-errors.md "Wrong-typed and malformed bodies".
/// </summary>
internal static class WrongTypeTestSupport
{
    public const string Text = "Enter text.";
    public const string Number = "Enter a number.";
    public const string WholeNumber = "Enter a whole number.";
    public const string List = "Enter a list.";
    public const string Item = "Enter an item.";

    private sealed record CsrfTokenResponse(string RequestToken);

    /// <summary>Bodies that are not a JSON object, or hold text that cannot be decoded.</summary>
    public static TheoryData<string> MalformedBodies => new()
    {
        "",
        "{",
        "{ not json",
        "[1]",
        "7",
        "null",
        """{"\uD800":1}""",
    };

    public static async Task<HttpResponseMessage> SendRawAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string json,
        string contentType = "application/json")
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var token = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(json, Encoding.UTF8, contentType),
        };
        request.Headers.Add("X-CSRF-TOKEN", token!.RequestToken);
        return await client.SendAsync(request);
    }

    public static async Task AssertWrongTypesAsync(
        HttpResponseMessage response,
        params (string Key, string Message)[] expected)
    {
        var problem = await ReadAsync(response);
        Assert.Equal("The request has values of the wrong kind.", problem.Title);
        Assert.Equal(
            expected.Select(error => $"{error.Key}: {error.Message}").Order(StringComparer.Ordinal),
            problem.Errors!
                .Select(error => $"{error.Key}: {string.Join('|', error.Value)}")
                .Order(StringComparer.Ordinal));
    }

    public static async Task AssertMalformedAsync(HttpResponseMessage response)
    {
        var problem = await ReadAsync(response);
        Assert.Equal("The request body is invalid.", problem.Title);
        Assert.Null(problem.Errors);
    }

    private static async Task<Shared.ProblemDto> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        // No parser, type or path detail leaks out (SEC-004).
        Assert.DoesNotContain("Exception", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("System.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Clutch.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("BytePosition", text, StringComparison.Ordinal);
        return JsonSerializer.Deserialize<Shared.ProblemDto>(
            text,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}

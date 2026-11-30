using System.Net;
using System.Text.Json;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Security.SecurityTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Security;

// specs/038-close-validation-gaps/contracts/validation-errors.md "Registration".
[Collection(SqlServerCollection.Name)]
public sealed class RegistrationValidationTests(SqlServerFixture fixture)
{
    private const string Title = "The registration details are invalid.";
    private const string EmailMessage = "Enter a valid email address of up to 256 characters.";

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("Abcdefg1", "Use at least 12 characters.|Include a symbol.")]
    [InlineData("alllowercase1!", "Include an uppercase letter.")]
    [InlineData("ALLUPPERCASE1!", "Include a lowercase letter.")]
    [InlineData("NoNumbersHere!", "Include a number.")]
    [InlineData("NoSymbolsHere1", "Include a symbol.")]
    [InlineData(null, "Use at least 12 characters.|Include an uppercase letter.|Include a lowercase letter.|Include a number.|Include a symbol.")]
    public async Task Each_failing_password_rule_is_named(string? password, string expected)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = NewEmail(), password });

        var errors = await ReadErrorsAsync(response);
        var error = Assert.Single(errors);
        Assert.Equal("password", error.Key);
        Assert.Equal(expected.Split('|'), error.Value);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(null)]
    [InlineData("not-an-address")]
    [InlineData("o'brien@example.com")]
    public async Task An_invalid_email_is_named_without_being_repeated(string? email)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email, password = Password });

        var errors = await ReadErrorsAsync(response);
        var error = Assert.Single(errors);
        Assert.Equal("email", error.Key);
        Assert.Equal([EmailMessage], error.Value);
        if (email is not null)
        {
            Assert.DoesNotContain(email, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Both_fields_are_named_in_one_response()
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = "user", password = "NoSymbolsHere1" });

        var errors = await ReadErrorsAsync(response);
        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Equal(["Include a symbol."], errors["password"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_existing_email_cannot_be_told_apart_from_a_new_one()
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var existing = await RegisterAsync(client);

        using var existingWeak = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = existing, password = "weak" });
        using var newWeak = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = NewEmail(), password = "weak" });
        using var existingValid = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = existing, password = Password });

        Assert.Equal(newWeak.StatusCode, existingWeak.StatusCode);
        Assert.Equal(await BodyAsync(newWeak), await BodyAsync(existingWeak));

        // A valid password reaches account creation, which fails as generically as before.
        Assert.Equal(HttpStatusCode.BadRequest, existingValid.StatusCode);
        var text = await existingValid.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(text);
        Assert.Equal(
            "The account could not be created.",
            problem.RootElement.GetProperty("title").GetString());
        Assert.False(problem.RootElement.TryGetProperty("errors", out _));
        Assert.DoesNotContain(existing, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("taken", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exists", text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("not-an-address", "weak")]
    [InlineData("o'brien@example.com", "wrong")]
    [InlineData("", "")]
    public async Task Sign_in_failures_stay_non_specific(string email, string password)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await PostJsonAsync(client, "/api/security/login", new { email, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await Shared.ProblemAsync(response);
        Assert.Equal("The sign-in details are invalid.", problem.Title);
        Assert.Null(problem.Errors);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private static async Task<Dictionary<string, string[]>> ReadErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Shared.ProblemAsync(response);
        Assert.Equal(Title, problem.Title);
        return problem.Errors!;
    }

    // The body without the per-request trace id.
    private static async Task<string> BodyAsync(HttpResponseMessage response)
    {
        var properties = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            await response.Content.ReadAsStringAsync())!;
        properties.Remove("traceId");
        return JsonSerializer.Serialize(properties.OrderBy(property => property.Key, StringComparer.Ordinal));
    }
}

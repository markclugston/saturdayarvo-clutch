using System.Net;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Security.SecurityTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Security;

// specs/038-close-validation-gaps/contracts/validation-errors.md "Registration".
[Collection(SqlServerCollection.Name)]
public sealed class RegistrationValidationTests(SqlServerFixture fixture)
{
    private const string Title = "The registration details are invalid.";
    private const string EmailMessage = "Enter a valid email address of up to 256 characters.";
    private const string ExistsMessage = "An account with this email already exists.";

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

    // specs/040-close-open-gaps/contracts/validation-errors.md "for a registered address".
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_registered_email_is_named_in_any_letter_case(bool upperCase)
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var existing = await RegisterAsync(client);
        var typed = upperCase ? existing.ToUpperInvariant() : existing;

        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = typed, password = Password });

        var error = Assert.Single(await ReadErrorsAsync(response));
        Assert.Equal("email", error.Key);
        Assert.Equal([ExistsMessage], error.Value);
        Assert.DoesNotContain(
            existing,
            await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await AccountCountAsync(existing));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_registered_email_is_named_beside_the_password_rules()
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var existing = await RegisterAsync(client);

        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email = existing, password = "NoSymbolsHere1" });

        var errors = await ReadErrorsAsync(response);
        Assert.Equal([ExistsMessage], errors["email"]);
        Assert.Equal(["Include a symbol."], errors["password"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Registrations_of_one_address_at_once_create_one_account()
    {
        var email = NewEmail();
        var clients = Enumerable.Range(0, 8)
            .Select(_ => Shared.CreateClient(fixture.Factory))
            .ToArray();

        var responses = await Task.WhenAll(clients.Select(client => PostJsonAsync(
            client,
            "/api/security/register",
            new { email, password = Password })));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.Created))
        {
            var error = Assert.Single(await ReadErrorsAsync(refused));
            Assert.Equal([ExistsMessage], error.Value);
        }

        Assert.Equal(1, await AccountCountAsync(email));
        Array.ForEach(responses, response => response.Dispose());
        Array.ForEach(clients, client => client.Dispose());
    }

    private async Task<int> AccountCountAsync(string email)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var normalized = email.ToUpperInvariant();
        return await db.Users.CountAsync(user => user.NormalizedEmail == normalized);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private static async Task<Dictionary<string, string[]>> ReadErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Shared.ProblemAsync(response);
        Assert.Equal(Title, problem.Title);
        return problem.Errors!;
    }
}

using System.Net;
using System.Net.Http.Json;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Accounts;

// specs/038-close-validation-gaps/contracts/validation-errors.md "Account description and currency"; the currency
// field was removed by 072.
[Collection(SqlServerCollection.Name)]
public sealed class AccountDescriptionValidationTests(SqlServerFixture fixture)
{
    // Server messages end with a full stop.
    private const string Blank = "Enter an account description.";
    private const string TooLong = "Enter a description of up to 200 characters.";
    private const string Identifier = "Remove account and card numbers from the description.";

    public static TheoryData<string?, string> InvalidDescriptions => new()
    {
        { null, Blank },
        { "", Blank },
        { "   ", Blank },
        { new string('a', 201), TooLong },
        { "Visa 4111 1111 1111 1111", Identifier },
        { "Account number 12345678", Identifier },
    };

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(InvalidDescriptions))]
    public async Task Create_says_why_the_description_is_rejected(string? description, string message)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await Shared.SendAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            new { description });

        await AssertDescriptionErrorAsync(response, message, description);
        Assert.Empty((await client.GetFromJsonAsync<List<AccountDto>>("/api/accounts"))!);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(InvalidDescriptions))]
    public async Task Update_says_why_the_description_is_rejected(string? description, string message)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Unchanged account");

        using var response = await Shared.SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/accounts/{accountId}",
            new { description });

        await AssertDescriptionErrorAsync(response, message, description);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = await db.Accounts.AsNoTracking().SingleAsync(item => item.Id == accountId);
        Assert.Equal("Unchanged account", account.Description);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_currency_code_in_the_request_is_ignored()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await Shared.SendAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            new { description = "Travel", currencyCode = "XXX" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(
            "currency", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private static async Task AssertDescriptionErrorAsync(
        HttpResponseMessage response,
        string message,
        string? submitted)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        // Nothing submitted is echoed (SEC-003).
        if (!string.IsNullOrWhiteSpace(submitted))
        {
            Assert.DoesNotContain(submitted, text, StringComparison.Ordinal);
        }

        var problem = await Shared.ProblemAsync(response);
        var error = Assert.Single(problem.Errors!);
        Assert.Equal("description", error.Key);
        Assert.Equal([message], error.Value);
    }

    private sealed record AccountDto(Guid Id);
}

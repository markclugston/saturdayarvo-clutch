using static Clutch.API.Tests.Integration.WrongTypeTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Accounts;

// The account and available balance endpoints.
[Collection(SqlServerCollection.Name)]
public sealed class AccountWrongTypeTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Adding_an_account_names_each_wrong_typed_value()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            """{"description":5,"currencyCode":["AUD"]}""");

        await AssertWrongTypesAsync(response, ("description", Text), ("currencyCode", Text));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("{}")]
    public async Task Changing_a_description_names_a_wrong_typed_value(string value)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Unchanged account");

        using var response = await SendRawAsync(
            client,
            HttpMethod.Patch,
            $"/api/accounts/{accountId}",
            $$"""{"description":{{value}}}""");

        await AssertWrongTypesAsync(response, ("description", Text));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"balanceDate":20260101}""", "balanceDate", Text)]
    [InlineData("""{"amount":"12.50"}""", "amount", Number)]
    [InlineData("""{"amount":1e400}""", "amount", Number)]
    public async Task Adding_an_available_balance_names_a_wrong_typed_value(
        string json,
        string field,
        string message)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Typed balance account");

        using var response = await SendRawAsync(
            client,
            HttpMethod.Post,
            $"/api/accounts/{accountId}/available-balances",
            json);

        await AssertWrongTypesAsync(response, (field, message));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Malformed account");

        using var add = await SendRawAsync(client, HttpMethod.Post, "/api/accounts", json);
        using var change = await SendRawAsync(client, HttpMethod.Patch, $"/api/accounts/{accountId}", json);
        using var balance = await SendRawAsync(
            client,
            HttpMethod.Post,
            $"/api/accounts/{accountId}/available-balances",
            json);

        await AssertMalformedAsync(add);
        await AssertMalformedAsync(change);
        await AssertMalformedAsync(balance);
    }
}

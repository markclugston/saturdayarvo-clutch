using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Mortgages;

[Collection(SqlServerCollection.Name)]
public sealed class MortgageWrongTypeTests(SqlServerFixture fixture)
{
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("openingBalance", "\"abc\"", Number)]
    [InlineData("openingBalance", "1e400", Number)]
    [InlineData("openingBalance", "-1e400", Number)]
    [InlineData("duration", "true", Number)]
    [InlineData("duration", "1e30", Number)]
    [InlineData("disbursalDate", "20000101", Text)]
    [InlineData("paymentFrequency", "[]", Text)]
    [InlineData("interestRateChanges", "{}", List)]
    [InlineData("version", "\"1\"", WholeNumber)]
    [InlineData("version", "1.5", WholeNumber)]
    public async Task A_wrong_typed_value_is_named_on_save(
        string field,
        string value,
        string message)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, existing) = await CreateMortgageAccountAsync(client);
        var json = $$"""{"{{field}}":{{value}}}""";

        using var change = await SendRawAsync(client, HttpMethod.Put, MortgagePath(accountId), json);

        await AssertWrongTypesAsync(change, (field, message));
        var stored = Assert.Single(await ListAsync(client));
        Assert.Equal(existing.Version, stored.Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_wrong_typed_value_is_named_and_domain_rules_wait()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        // The zero duration also breaks a rule, which is checked only once every type is right.
        const string json = """
            {"duration":0,"openingBalance":"abc","interestRateChanges":[
              {"newInterestRate":5,"effectiveDate":"2000-01-01"},
              {"newInterestRate":1e400,"effectiveDate":2},
              3]}
            """;

        using var response = await SendRawAsync(client, HttpMethod.Put, MortgagePath(accountId), json);

        await AssertWrongTypesAsync(
            response,
            ("openingBalance", Number),
            ("interestRateChanges[1].newInterestRate", Number),
            ("interestRateChanges[1].effectiveDate", Text),
            ("interestRateChanges[2]", Item));
        Assert.Equal(0, (await GetAsync(client, accountId)).Version);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var change = await SendRawAsync(client, HttpMethod.Put, MortgagePath(Guid.NewGuid()), json);

        await AssertMalformedAsync(change);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Missing_values_are_still_judged_by_the_mortgage_rules_and_other_types_refused()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        var accountId = await CreateAccountAsync(client);

        using var empty = await SendRawAsync(client, HttpMethod.Put, MortgagePath(accountId), """{"version":0}""");
        using var notJson = await SendRawAsync(client, HttpMethod.Put, MortgagePath(accountId), "{}", "text/plain");

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("The mortgage is invalid.", (await ProblemAsync(empty)).Title);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, notJson.StatusCode);
    }
}

using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;

namespace Clutch.API.Tests.Integration.Assets;

[Collection(SqlServerCollection.Name)]
public sealed class AssetWrongTypeTests(SqlServerFixture fixture)
{
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"name":5}""", "name", Text)]
    [InlineData("""{"description":true}""", "description", Text)]
    [InlineData("""{"currencyCode":36}""", "currencyCode", Text)]
    [InlineData("""{"valuations":"none"}""", "valuations", List)]
    [InlineData("""{"valuations":[7]}""", "valuations[0]", Item)]
    [InlineData("""{"valuations":[{},{"value":true}]}""", "valuations[1].value", Number)]
    [InlineData("""{"valuations":[{},{"value":1e400}]}""", "valuations[1].value", Number)]
    [InlineData("""{"valuations":[{"id":1}]}""", "valuations[0].id", Text)]
    [InlineData("""{"valuations":[{"valuationDate":{}}]}""", "valuations[0].valuationDate", Text)]
    [InlineData("""{"editId":9}""", "editId", Text)]
    public async Task A_wrong_typed_value_is_named_on_add_and_change(string json, string field, string message)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var existing = await CreateAsync(client, Body());

        using var add = await SendRawAsync(client, HttpMethod.Post, "/api/assets", json);
        using var change = await SendRawAsync(client, HttpMethod.Put, $"/api/assets/{existing.Id}", json);

        await AssertWrongTypesAsync(add, (field, message));
        await AssertWrongTypesAsync(change, (field, message));
        Assert.Equal("House", Assert.Single((await ListAsync(client)).Assets).Name);
    }

    // The rule fields are read on a change only (053).
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"incomeAccounts":"a"}""", "incomeAccounts", List)]
    [InlineData("""{"incomeAccounts":[7]}""", "incomeAccounts[0]", Item)]
    [InlineData("""{"incomeAccounts":[{"accountId":5}]}""", "incomeAccounts[0].accountId", Text)]
    [InlineData("""{"incomeAccounts":[{"descriptions":"rent"}]}""", "incomeAccounts[0].descriptions", List)]
    [InlineData("""{"incomeAccounts":[{"descriptions":["a",7]}]}""", "incomeAccounts[0].descriptions[1]", Text)]
    [InlineData("""{"expenseAccounts":{}}""", "expenseAccounts", List)]
    [InlineData("""{"expenseAccounts":["a"]}""", "expenseAccounts[0]", Item)]
    [InlineData("""{"expenseAccounts":[{"accountId":{}}]}""", "expenseAccounts[0].accountId", Text)]
    [InlineData("""{"expenseAccounts":[{"descriptions":"fuel"}]}""", "expenseAccounts[0].descriptions", List)]
    [InlineData("""{"expenseAccounts":[{"descriptions":["a",7]}]}""", "expenseAccounts[0].descriptions[1]", Text)]
    public async Task A_wrong_typed_cash_flow_rule_is_named_on_change_and_not_read_on_add(
        string json,
        string field,
        string message)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var existing = await CreateAsync(client, Body());

        using var change = await SendRawAsync(client, HttpMethod.Put, $"/api/assets/{existing.Id}", json);
        using var add = await SendRawAsync(
            client,
            HttpMethod.Post,
            "/api/assets",
            """{"name":"Other","currencyCode":"AUD","valuations":[{"value":1,"valuationDate":"2026-01-01"}],"""
            + json[1..]);

        await AssertWrongTypesAsync(change, (field, message));
        Assert.Equal(System.Net.HttpStatusCode.Created, add.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_wrong_typed_value_is_named_in_one_response()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(
            client,
            HttpMethod.Post,
            "/api/assets",
            """{"name":1,"valuations":[{"value":"100"},{"value":2,"valuationDate":3}]}""");

        await AssertWrongTypesAsync(
            response,
            ("name", Text),
            ("valuations[0].value", Number),
            ("valuations[1].valuationDate", Text));
        Assert.Empty((await ListAsync(client)).Assets);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var add = await SendRawAsync(client, HttpMethod.Post, "/api/assets", json);
        using var change = await SendRawAsync(client, HttpMethod.Put, $"/api/assets/{Guid.NewGuid()}", json);

        await AssertMalformedAsync(add);
        await AssertMalformedAsync(change);
    }
}

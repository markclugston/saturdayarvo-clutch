using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categories;

[Collection(SqlServerCollection.Name)]
public sealed class CategoryNodeWrongTypeTests(SqlServerFixture fixture)
{
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"name":5}""", "name")]
    [InlineData("""{"name":"Food","parentId":7}""", "parentId")]
    [InlineData("""{"name":"Food","parentId":"not-an-id"}""", "parentId")]
    public async Task Adding_names_a_wrong_typed_value(string json, string field)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(client, HttpMethod.Post, "/api/category-nodes", json);

        await AssertWrongTypesAsync(response, (field, Text));
        Assert.Equal("[]", await client.GetStringAsync("/api/category-nodes"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Adding_names_every_wrong_typed_value()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(
            client,
            HttpMethod.Post,
            "/api/category-nodes",
            """{"name":[],"parentId":{}}""");

        await AssertWrongTypesAsync(response, ("name", Text), ("parentId", Text));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Renaming_names_a_wrong_typed_value()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(
            client,
            HttpMethod.Patch,
            $"/api/category-nodes/{Guid.NewGuid()}",
            """{"name":true}""");

        await AssertWrongTypesAsync(response, ("name", Text));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        using var add = await SendRawAsync(client, HttpMethod.Post, "/api/category-nodes", json);
        using var rename = await SendRawAsync(
            client,
            HttpMethod.Patch,
            $"/api/category-nodes/{Guid.NewGuid()}",
            json);

        await AssertMalformedAsync(add);
        await AssertMalformedAsync(rename);
    }
}

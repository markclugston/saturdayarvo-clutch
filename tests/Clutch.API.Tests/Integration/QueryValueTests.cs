using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;

namespace Clutch.API.Tests.Integration;

// specs/039-close-remaining-gaps/contracts/validation-errors.md "Wrong-typed values".
[Collection(SqlServerCollection.Name)]
public sealed class QueryValueTests(SqlServerFixture fixture)
{
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    [InlineData("1&version=1")]
    public async Task A_mortgage_version_of_the_wrong_kind_is_named_and_nothing_is_deleted(string version)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var mortgage = await CreateAsync(client, Body());

        using var response = await SendAsync(
            client, HttpMethod.Delete, $"/api/mortgages/{mortgage.Id}?version={version}", null);

        await AssertWrongTypesAsync(response, ("version", WholeNumber));
        Assert.Single(await ListAsync(client));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("")]
    [InlineData("?version=")]
    public async Task A_missing_mortgage_version_is_still_asked_for(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var mortgage = await CreateAsync(client, Body());

        using var response = await SendAsync(
            client, HttpMethod.Delete, $"/api/mortgages/{mortgage.Id}{query}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(["Provide the mortgage version"], problem.Errors!["version"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_mortgage_is_deleted_with_its_version()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var mortgage = await CreateAsync(client, Body());

        using var response = await SendAsync(
            client, HttpMethod.Delete, $"/api/mortgages/{mortgage.Id}?version={mortgage.Version}", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    public async Task A_page_size_of_the_wrong_kind_is_named(string pageSize)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await client.GetAsync(
            $"/api/accounts/{accountId}/transactions?pageSize={pageSize}");

        await AssertWrongTypesAsync(response, ("pageSize", WholeNumber));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("", HttpStatusCode.OK)]
    [InlineData("?pageSize=", HttpStatusCode.OK)]
    [InlineData("?pageSize=10", HttpStatusCode.OK)]
    [InlineData("?pageSize=0", HttpStatusCode.BadRequest)]
    public async Task A_page_size_of_the_right_kind_behaves_as_before(string query, HttpStatusCode expected)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await client.GetAsync($"/api/accounts/{accountId}/transactions{query}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("abc")]
    [InlineData("7")]
    public async Task An_import_review_id_of_the_wrong_kind_is_named(string reviewId)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await client.GetAsync(
            $"/api/accounts/{accountId}/import-status?reviewId={reviewId}");

        await AssertWrongTypesAsync(response, ("reviewId", Text));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("")]
    [InlineData("?reviewId=")]
    public async Task Import_status_without_a_review_id_is_read_as_before(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await client.GetAsync($"/api/accounts/{accountId}/import-status{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signed_out_callers_are_refused_before_any_value_is_read()
    {
        using var client = CreateClient(fixture.Factory);

        using var response = await client.GetAsync(
            $"/api/accounts/{Guid.NewGuid()}/transactions?pageSize=abc");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

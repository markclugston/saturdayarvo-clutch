using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration;

// specs/040-close-open-gaps/contracts/validation-errors.md "Target ids".
[Collection(SqlServerCollection.Name)]
public sealed class TargetIdTests(SqlServerFixture fixture)
{
    private const string ZeroId = "00000000-0000-0000-0000-000000000000";

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("")]
    [InlineData("?reviewId=")]
    [InlineData("?reviewId=abc")]
    [InlineData($"?reviewId={ZeroId}")]
    public async Task Ending_another_import_names_an_unusable_review_id(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await SendAsync(
            client, HttpMethod.Delete, $"/api/accounts/{accountId}/active-import-review{query}", null);

        await AssertTargetAsync(
            response,
            "ImportTargetRequired",
            "reviewId",
            "Provide the exact review ID returned by import status.");
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("")]
    [InlineData("?editId=")]
    [InlineData("?editId=abc")]
    [InlineData($"?editId={ZeroId}")]
    public async Task Ending_another_asset_edit_names_an_unusable_edit_id(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await SendAsync(
            client, HttpMethod.Delete, $"/api/assets/{Guid.NewGuid()}/active-edit{query}", null);

        await AssertTargetAsync(
            response,
            "AssetEditTargetRequired",
            "editId",
            "Provide the exact edit ID returned by edit status.");
    }

    private static async Task AssertTargetAsync(
        HttpResponseMessage response,
        string code,
        string field,
        string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(["code", field], problem.Errors!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([code], problem.Errors["code"]);
        Assert.Equal([message], problem.Errors[field]);
    }
}

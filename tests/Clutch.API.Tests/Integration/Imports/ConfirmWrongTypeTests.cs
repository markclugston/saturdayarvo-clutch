using System.Net;
using System.Net.Http.Json;
using System.Text;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;

namespace Clutch.API.Tests.Integration.Imports;

// specs/039-close-remaining-gaps/contracts/validation-errors.md "Wrong-typed values".
[Collection(SqlServerCollection.Name)]
public sealed class ConfirmWrongTypeTests(SqlServerFixture fixture)
{
    private const string Field = "confirmPossibleDuplicates";
    private const string Boolean = "Enter true or false.";

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("\"yes\"")]
    [InlineData("\"true\"")]
    [InlineData("1")]
    [InlineData("[]")]
    public async Task A_wrong_typed_confirmation_is_named_and_nothing_is_imported(string value)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var reviewId = await CreateReviewAsync(client, accountId);

        using var response = await SendRawAsync(
            client, HttpMethod.Post, ConfirmPath(reviewId), $$"""{"{{Field}}":{{value}}}""");

        await AssertWrongTypesAsync(response, (Field, Boolean));
        Assert.Equal(0, await TransactionCountAsync(client, accountId));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await SendRawAsync(
            client, HttpMethod.Post, ConfirmPath(Guid.NewGuid()), json);

        await AssertMalformedAsync(response);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("{}")]
    [InlineData("""{"confirmPossibleDuplicates":null}""")]
    [InlineData("""{"ConfirmPossibleDuplicates":false}""")]
    public async Task A_confirmation_left_out_is_read_as_false(string json)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var reviewId = await CreateReviewAsync(client, accountId);

        using var response = await SendRawAsync(client, HttpMethod.Post, ConfirmPath(reviewId), json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await TransactionCountAsync(client, accountId));
    }

    private static string ConfirmPath(Guid reviewId) => $"/api/import-reviews/{reviewId}/confirm";

    private async Task<Guid> CreateReviewAsync(HttpClient client, Guid accountId)
    {
        var configurationId = await CsvFileConfigurationSeed.ForAccountAsync(
            fixture,
            accountId,
            new ImportMapping(
                0,
                1,
                "yyyy-MM-dd",
                ImportAmountMode.Signed,
                SignedAmountColumn: 2,
                IncomingSign: IncomingSign.Positive,
                NumberFormat: "dot-decimal-comma-grouping"));
        using var token = await client.GetAsync("/api/security/csrf-token");
        token.EnsureSuccessStatusCode();
        var csrf = await token.Content.ReadFromJsonAsync<Token>();
        using var content = new MultipartFormDataContent
        {
            {
                new ByteArrayContent(Encoding.UTF8.GetBytes("Date,Description,Amount\n2025-01-15,Market,10.00")),
                "file",
                "transactions.csv"
            },
            { new StringContent(configurationId.ToString()), "configurationId" },
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/accounts/{accountId}/import-reviews")
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf!.RequestToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Review>())!.Id;
    }

    private static async Task<int> TransactionCountAsync(HttpClient client, Guid accountId)
    {
        var page = await client.GetFromJsonAsync<Page>($"/api/accounts/{accountId}/transactions");
        return page!.Items.Count;
    }

    private sealed record Token(string RequestToken);

    private sealed record Review(Guid Id);

    private sealed record Page(List<object> Items);
}

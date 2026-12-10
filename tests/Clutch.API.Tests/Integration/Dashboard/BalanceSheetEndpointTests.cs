using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clutch.API.Tests.Integration.Accounts;
using Clutch.API.Tests.Integration.Assets;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class BalanceSheetEndpointTests(SqlServerFixture fixture)
{
    private sealed record Response(string Month, List<Sheet> Sheets);

    private sealed record Sheet(
        string CurrencyCode,
        Totals Latest,
        Totals? Prior,
        List<Line> Assets,
        List<Line> Liabilities,
        List<TrendPoint> Trend);

    private sealed record Totals(
        [property: JsonPropertyName("month")] string Name,
        string TotalAssets,
        string TotalLiabilities,
        string NetPosition);

    private sealed record Line(string Kind, Guid? Id, string Name, string Amount);

    private sealed record TrendPoint(
        [property: JsonPropertyName("month")] string Name,
        string? TotalAssets,
        string? TotalLiabilities,
        string? NetPosition);

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    // Day 1 of the month that many months before this one.
    private static DateOnly MonthsAgo(int months) => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-months);

    private static string Url(DateOnly asOf) => $"/api/balance-sheet?asOf={asOf:yyyy-MM-dd}";

    private static async Task<Response> ReadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Response>(Url(Today)))!;

    private static async Task<Guid> CreateAssetAsync(
        HttpClient client,
        string name,
        string currencyCode,
        params (decimal Value, DateOnly Date)[] valuations) =>
        (await AssetTestSupport.CreateAsync(client, AssetTestSupport.Body(
            name: name,
            currencyCode: currencyCode,
            valuations: valuations
                .Select(item => AssetTestSupport.Valuation(item.Value, item.Date.ToString("yyyy-MM-dd")))
                .ToArray()))).Id;

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Assets_and_liabilities_are_listed_at_the_latest_month_end()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var loan = await CreateAccountAsync(client, "Home Loan Offset");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(1), -872_416.32m);
        var property = await CreateAssetAsync(client, "Property", "AUD", (2_574_842.80m, MonthsAgo(1)), (9m, MonthsAgo(0)));

        var body = await ReadAsync(client);

        Assert.Equal(MonthsAgo(1).ToString("yyyy-MM"), body.Month);
        var sheet = Assert.Single(body.Sheets);
        Assert.Equal("AUD", sheet.CurrencyCode);
        Assert.Equal(
            [new Line("asset", property, "Property", "2574842.80"), new Line("savings", null, "Savings", "0.00")],
            sheet.Assets);
        Assert.Equal([new Line("account", loan, "Home Loan Offset", "872416.32")], sheet.Liabilities);
        Assert.Equal(13, sheet.Trend.Count);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Only_the_callers_accounts_and_assets_appear()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var foreign = await CreateAccountAsync(other, "Theirs");
        await SeedTransactionAsync(fixture, foreign, MonthsAgo(1), -999m);
        var foreignAsset = await CreateAssetAsync(other, "Their Asset", "AUD", (999m, MonthsAgo(1)));
        var own = await CreateAccountAsync(client, "Mine");
        await SeedTransactionAsync(fixture, own, MonthsAgo(1), 5m);

        var sheet = Assert.Single((await ReadAsync(client)).Sheets);

        Assert.Equal([new Line("savings", null, "Savings", "5.00")], sheet.Assets);
        Assert.Empty(sheet.Liabilities);
        Assert.DoesNotContain(
            sheet.Assets.Concat(sheet.Liabilities),
            line => line.Id == foreign || line.Id == foreignAsset);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task With_no_data_one_empty_aud_sheet_is_returned()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        var sheet = Assert.Single((await ReadAsync(client)).Sheets);

        Assert.Equal("AUD", sheet.CurrencyCode);
        Assert.Equal("0.00", sheet.Latest.NetPosition);
        Assert.Null(sheet.Prior);
        Assert.Empty(sheet.Assets);
        Assert.Empty(sheet.Liabilities);
        Assert.All(sheet.Trend, point => Assert.Null(point.NetPosition));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_response_carries_only_the_contract_fields()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAssetAsync(client, "Property", "AUD", (1m, MonthsAgo(2)));

        using var body = JsonDocument.Parse(await client.GetStringAsync(Url(Today)));

        Assert.Equal(["month", "sheets"], body.RootElement.EnumerateObject().Select(property => property.Name));
        var sheet = Assert.Single(body.RootElement.GetProperty("sheets").EnumerateArray());
        Assert.Equal(
            ["currencyCode", "latest", "prior", "assets", "liabilities", "trend"],
            sheet.EnumerateObject().Select(property => property.Name));
        Assert.Equal(
            ["month", "totalAssets", "totalLiabilities", "netPosition"],
            sheet.GetProperty("latest").EnumerateObject().Select(property => property.Name));
        Assert.Equal(
            ["kind", "id", "name", "amount"],
            sheet.GetProperty("assets")[0].EnumerateObject().Select(property => property.Name));
        var savings = sheet.GetProperty("assets").EnumerateArray().Single(line => line.GetProperty("kind").GetString() == "savings");
        Assert.Equal(JsonValueKind.Null, savings.GetProperty("id").ValueKind);
        Assert.Equal(
            ["month", "totalAssets", "totalLiabilities", "netPosition"],
            sheet.GetProperty("trend")[0].EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_trend_month_with_no_liabilities_sends_zero_and_another_users_data_never_appears()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var foreign = await CreateAccountAsync(other, "Theirs");
        await SeedTransactionAsync(fixture, foreign, MonthsAgo(1), -999m);
        var own = await CreateAccountAsync(client, "Mine");
        await SeedTransactionAsync(fixture, own, MonthsAgo(1), 5m);

        var sheet = Assert.Single((await ReadAsync(client)).Sheets);

        Assert.Equal("5.00", sheet.Trend[^1].TotalAssets);
        Assert.Equal("0.00", sheet.Trend[^1].TotalLiabilities);
        Assert.Equal("5.00", sheet.Trend[^1].NetPosition);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Reading_changes_nothing_and_the_endpoint_accepts_no_writes()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Everyday");
        await SeedTransactionAsync(fixture, account, MonthsAgo(1), 40m);
        var before = await client.GetStringAsync(Url(Today));

        var after = await client.GetStringAsync(Url(Today));
        using var post = await SendAsync(client, HttpMethod.Post, "/api/balance-sheet", new { });
        using var delete = await SendAsync(client, HttpMethod.Delete, "/api/balance-sheet", null);

        Assert.Equal(before, after);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, post.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, delete.StatusCode);
    }

    private sealed record DashboardResponse(List<DashboardPosition> NetPositions);

    private sealed record DashboardPosition(string CurrencyCode, Totals Latest, Totals? Prior);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Each_sheets_latest_and_prior_equal_the_dashboard_net_position_card_to_the_cent()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var loan = await CreateAccountAsync(client, "Loan");
        var everyday = await CreateAccountAsync(client, "Everyday");
        var yen = await CreateAccountAsync(client, "Yen", "JPY");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(2), -500.37m);
        await SeedTransactionAsync(fixture, loan, MonthsAgo(1), -613.10m);
        await SeedTransactionAsync(fixture, everyday, MonthsAgo(2), 20.15m);
        await SeedTransactionAsync(fixture, yen, MonthsAgo(1), 5000m);
        await CreateAssetAsync(client, "Property", "AUD", (1000.99m, MonthsAgo(2)), (1200.01m, MonthsAgo(1)));

        var sheets = (await ReadAsync(client)).Sheets;
        var cards = (await client.GetFromJsonAsync<DashboardResponse>(
            $"/api/dashboard/cash-at-bank-delta?asOf={Today:yyyy-MM-dd}"))!.NetPositions;

        Assert.Equal(["AUD", "JPY"], sheets.Select(sheet => sheet.CurrencyCode));
        Assert.Equal(cards.Select(card => card.CurrencyCode), sheets.Select(sheet => sheet.CurrencyCode));
        Assert.Equal(cards.Select(card => card.Latest), sheets.Select(sheet => sheet.Latest));
        Assert.Equal(cards.Select(card => card.Prior), sheets.Select(sheet => sheet.Prior));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Lines_add_up_to_the_totals_and_the_trend_ends_at_the_latest_net_position()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var card = await CreateAccountAsync(client, "Card");
        var everyday = await CreateAccountAsync(client, "Everyday");
        await SeedTransactionAsync(fixture, card, MonthsAgo(1), -0.07m);
        await SeedTransactionAsync(fixture, everyday, MonthsAgo(3), 1234.56m);
        await CreateAssetAsync(client, "Property", "AUD", (100000.10m, MonthsAgo(2)));

        var sheet = Assert.Single((await ReadAsync(client)).Sheets);

        Assert.Equal(sheet.Latest.TotalAssets, sheet.Assets.Sum(line => decimal.Parse(line.Amount)).ToString("F2"));
        Assert.Equal(sheet.Latest.TotalLiabilities, sheet.Liabilities.Sum(line => decimal.Parse(line.Amount)).ToString("F2"));
        Assert.Equal(sheet.Latest.NetPosition, sheet.Trend[^1].NetPosition);
        Assert.Equal(sheet.Latest.TotalAssets, sheet.Trend[^1].TotalAssets);
        Assert.Equal(sheet.Latest.TotalLiabilities, sheet.Trend[^1].TotalLiabilities);
        Assert.Null(sheet.Trend[0].TotalAssets);
        Assert.Null(sheet.Trend[0].TotalLiabilities);
        Assert.All(
            sheet.Trend.Where(point => point.NetPosition is not null),
            point => Assert.Equal(
                decimal.Parse(point.NetPosition!),
                decimal.Parse(point.TotalAssets!) - decimal.Parse(point.TotalLiabilities!)));
        Assert.Equal(MonthsAgo(1).ToString("yyyy-MM"), sheet.Trend[^1].Name);
        Assert.Equal(MonthsAgo(13).ToString("yyyy-MM"), sheet.Trend[0].Name);
        Assert.Null(sheet.Trend[0].NetPosition);
        Assert.NotNull(sheet.Trend[10].NetPosition);
    }

    [Theory]
    [InlineData(-1000, 400, false, "600.00")]
    [InlineData(-1000, 1500, true, "500.00")]
    [InlineData(-1000, null, false, "1000.00")]
    [InlineData(1000, 400, true, "1000.00")]
    [Trait("Category", "SqlServer")]
    public async Task A_negative_account_is_a_liability_only_if_still_negative_after_its_available_amount(
        int balance,
        int? available,
        bool counted,
        string amount)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Offset");
        await SeedTransactionAsync(fixture, account, MonthsAgo(1), balance);
        if (available is { } value)
        {
            using var created = await SendAsync(
                client,
                HttpMethod.Post,
                $"/api/accounts/{account}/available-balances",
                new { balanceDate = MonthsAgo(1).ToString("yyyy-MM-dd"), amount = value });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var sheet = Assert.Single((await ReadAsync(client)).Sheets);

        if (counted)
        {
            Assert.Empty(sheet.Liabilities);
            Assert.Equal([new Line("savings", null, "Savings", amount)], sheet.Assets);
        }
        else
        {
            Assert.Equal([new Line("account", account, "Offset", amount)], sheet.Liabilities);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("?asOf=nope")]
    [InlineData("?asOf=2000-01-01")]
    [Trait("Category", "SqlServer")]
    public async Task A_bad_as_of_is_400_naming_the_field(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await client.GetAsync($"/api/balance-sheet{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["asOf"], (await ProblemAsync(response)).Errors!.Keys);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signed_out_requests_are_unauthorized()
    {
        using var anonymous = CreateClient(fixture.Factory);

        using var response = await anonymous.GetAsync(Url(Today));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

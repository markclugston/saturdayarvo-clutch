using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clutch.API.Tests.Integration.Accounts;
using Clutch.API.Tests.Integration.Assets;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class CashAtBankDeltaEndpointTests(SqlServerFixture fixture)
{
    private sealed record Response(List<Chart> Charts, List<Position> NetPositions);

    private sealed record Position(string CurrencyCode, Totals Latest, Totals? Prior);

    private sealed record Totals(
        [property: JsonPropertyName("month")] string Name,
        string TotalAssets,
        string TotalLiabilities,
        string NetPosition);

    private sealed record Chart(string CurrencyCode, List<MonthDto> Months);

    private sealed record MonthDto(
        [property: JsonPropertyName("month")] string Name,
        string Total,
        string Delta);

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    // Day 1 of the month that many months before this one.
    private static DateOnly MonthsAgo(int months) => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-months);

    private static string Url(DateOnly asOf) => $"/api/dashboard/cash-at-bank-delta?asOf={asOf:yyyy-MM-dd}";

    private static async Task<Response> ReadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Response>(Url(Today)))!;

    private static Task CreateAssetAsync(
        HttpClient client,
        string currencyCode,
        params (decimal Value, DateOnly Date)[] valuations) =>
        AssetTestSupport.CreateAsync(client, AssetTestSupport.Body(
            currencyCode: currencyCode,
            valuations: valuations
                .Select(item => AssetTestSupport.Valuation(item.Value, item.Date.ToString("yyyy-MM-dd")))
                .ToArray()));

    private static Totals Month(int monthsAgo, string assets, string liabilities, string net) =>
        new(MonthsAgo(monthsAgo).ToString("yyyy-MM"), assets, liabilities, net);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Net_positions_total_asset_valuations_and_account_values_at_each_month_end()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var loan = await CreateAccountAsync(client, "Loan");
        var savings = await CreateAccountAsync(client, "Savings");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(2), -500m);
        await SeedTransactionAsync(fixture, savings, MonthsAgo(2), 20m);
        // The valuation dated this month is after both month ends.
        await CreateAssetAsync(client, "AUD", (1000m, MonthsAgo(2)), (9999m, MonthsAgo(0)));
        using var created = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/accounts/{loan}/available-balances",
            new { balanceDate = MonthsAgo(1).ToString("yyyy-MM-dd"), amount = 80.5m });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var position = Assert.Single((await ReadAsync(client)).NetPositions);

        Assert.Equal("AUD", position.CurrencyCode);
        Assert.Equal(Month(1, "1020.00", "419.50", "600.50"), position.Latest);
        Assert.Equal(Month(2, "1020.00", "500.00", "520.00"), position.Prior);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_mortgage_counts_only_through_its_linked_accounts_balance()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client, "Loan");
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(1), -750m);
        await CreateAsync(client, Body("Linked", accountId: accountId.ToString()));
        await CreateAsync(client, Body("Unlinked"));

        var position = Assert.Single((await ReadAsync(client)).NetPositions);

        Assert.Equal(Month(1, "0.00", "750.00", "-750.00"), position.Latest);
        Assert.Null(position.Prior);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Each_currency_has_its_own_net_position_including_one_with_assets_only()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(1), 10m);
        await CreateAssetAsync(client, "JPY", (5000m, MonthsAgo(1)));

        var body = await ReadAsync(client);

        Assert.Equal(["AUD", "JPY"], body.NetPositions.Select(position => position.CurrencyCode));
        Assert.Equal(Month(1, "10.00", "0.00", "10.00"), body.NetPositions[0].Latest);
        Assert.Equal(Month(1, "5000", "0", "5000"), body.NetPositions[1].Latest);
        Assert.Equal(["AUD"], body.Charts.Select(chart => chart.CurrencyCode));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Only_the_callers_accounts_and_assets_make_up_a_net_position()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var foreign = await CreateAccountAsync(other, "Theirs");
        await SeedTransactionAsync(fixture, foreign, MonthsAgo(1), -999m);
        await CreateAssetAsync(other, "AUD", (999m, MonthsAgo(1)));

        Assert.Empty((await ReadAsync(client)).NetPositions);

        await CreateAssetAsync(client, "AUD", (1m, MonthsAgo(1)));
        var position = Assert.Single((await ReadAsync(client)).NetPositions);
        Assert.Equal(Month(1, "1.00", "0.00", "1.00"), position.Latest);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_net_position_carries_only_its_currency_months_and_totals()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAssetAsync(client, "AUD", (1m, MonthsAgo(2)));

        using var body = JsonDocument.Parse(await client.GetStringAsync(Url(Today)));

        Assert.Equal(["charts", "netPositions"], body.RootElement.EnumerateObject().Select(property => property.Name));
        var position = Assert.Single(body.RootElement.GetProperty("netPositions").EnumerateArray());
        Assert.Equal(["currencyCode", "latest", "prior"], position.EnumerateObject().Select(property => property.Name));
        foreach (var name in new[] { "latest", "prior" })
        {
            Assert.Equal(
                ["month", "totalAssets", "totalLiabilities", "netPosition"],
                position.GetProperty(name).EnumerateObject().Select(property => property.Name));
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Returns_monthly_totals_and_deltas_per_currency_in_minor_units()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client, "Everyday");
        await CreateAccountAsync(client, "Yen", "JPY");
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(2), 100m);
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(1), 150m);
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(1), null);

        var body = await ReadAsync(client);

        Assert.Equal(["AUD", "JPY"], body.Charts.Select(chart => chart.CurrencyCode));
        var chart = body.Charts[0];
        var month = Assert.Single(chart.Months);
        Assert.Equal(MonthsAgo(1).ToString("yyyy-MM"), month.Name);
        Assert.Equal("150.00", month.Total);
        Assert.Equal("50.00", month.Delta);
        Assert.Empty(body.Charts[1].Months);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_response_carries_no_account_data()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client, "Everyday");
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(2), 100m);

        using var body = JsonDocument.Parse(await client.GetStringAsync(Url(Today)));

        var chart = Assert.Single(body.RootElement.GetProperty("charts").EnumerateArray());
        Assert.Equal(["currencyCode", "months"], chart.EnumerateObject().Select(property => property.Name));
        var month = Assert.Single(chart.GetProperty("months").EnumerateArray());
        Assert.Equal(["month", "total", "delta"], month.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Owned_available_amounts_take_precedence_over_balances()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var loan = await CreateAccountAsync(client, "A loan");
        var savings = await CreateAccountAsync(client, "B savings");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(2), -500m);
        await SeedTransactionAsync(fixture, savings, MonthsAgo(2), 20m);
        using var created = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/accounts/{loan}/available-balances",
            new { balanceDate = MonthsAgo(1).ToString("yyyy-MM-dd"), amount = 80.5m });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var month = Assert.Single(Assert.Single((await ReadAsync(client)).Charts).Months);

        Assert.Equal("100.50", month.Total);
        // The loan's negative balance counted as zero the month before.
        Assert.Equal("80.50", month.Delta);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Only_the_callers_accounts_are_counted()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var foreign = await CreateAccountAsync(other, "Theirs");
        await SeedTransactionAsync(fixture, foreign, MonthsAgo(2), 999m);

        Assert.Empty((await ReadAsync(client)).Charts);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_current_month_is_ignored_because_it_has_not_ended()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(2), 100m);
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(0), 999m);

        var month = Assert.Single(Assert.Single((await ReadAsync(client)).Charts).Months);

        Assert.Equal("100.00", month.Total);
        Assert.Equal("0.00", month.Delta);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?asOf=nope")]
    [InlineData("?asOf=2000-01-01")]
    [Trait("Category", "SqlServer")]
    public async Task A_bad_as_of_is_400_naming_the_field(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await client.GetAsync($"/api/dashboard/cash-at-bank-delta{query}");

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

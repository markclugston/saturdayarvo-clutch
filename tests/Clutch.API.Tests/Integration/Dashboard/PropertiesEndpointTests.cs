using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clutch.API.Tests.Integration.Accounts;
using Clutch.API.Tests.Integration.Assets;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class PropertiesEndpointTests(SqlServerFixture fixture)
{
    private sealed record Response(List<AssetChart> Assets);

    private sealed record AssetChart(string Name, string CurrencyCode, Latest? LatestValuation, List<AssetMonth> Months, string Debt);

    private sealed record Latest(string Value, string ValuationDate);

    private sealed record AssetMonth(
        [property: JsonPropertyName("month")] string Name,
        string Position,
        string Income,
        string Expense);

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    // Day 1 of the month that many months before this one.
    private static DateOnly MonthsAgo(int months) => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-months);

    private static string Url(DateOnly asOf) => $"/api/dashboard/properties?asOf={asOf:yyyy-MM-dd}";

    private static async Task<Response> ReadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Response>(Url(Today)))!;

    // An asset with one income and one expense account, saved through the API.
    private static async Task<AssetTestSupport.DetailDto> CreateQualifyingAssetAsync(
        HttpClient client,
        string name,
        Guid income,
        Guid expense,
        params (decimal Value, DateOnly Date)[] valuations)
    {
        var created = await AssetTestSupport.CreateAsync(client, AssetTestSupport.Body(
            name: name,
            valuations: valuations.Length == 0
                ? [AssetTestSupport.Valuation(1m, MonthsAgo(3).ToString("yyyy-MM-dd"))]
                : valuations.Select(item => AssetTestSupport.Valuation(item.Value, item.Date.ToString("yyyy-MM-dd"))).ToArray()));
        return await AssetTestSupport.SaveRulesAsync(
            client,
            created,
            [AssetTestSupport.Income(income, "Rent")],
            [AssetTestSupport.Expense(expense)]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Asset_net_positions_accumulate_matching_transactions_and_order_by_name()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var bills = await CreateAccountAsync(client, "Bills out");
        await SeedTransactionAsync(fixture, bills, MonthsAgo(2), null, "Plumber", 500m);
        await SeedTransactionAsync(fixture, rent, MonthsAgo(1), null, "Weekly rent", 2000m);
        await SeedTransactionAsync(fixture, rent, MonthsAgo(1), null, "Bond", 99m);
        await SeedTransactionAsync(fixture, bills, MonthsAgo(1), null, "Rates", 800m);
        await SeedTransactionAsync(fixture, bills, MonthsAgo(0), null, "Not ended", 7m);
        await CreateQualifyingAssetAsync(client, "Zebra Unit", rent, bills);
        await CreateQualifyingAssetAsync(client, "Apartment", rent, bills);

        var charts = (await ReadAsync(client)).Assets;

        Assert.Equal(["Apartment", "Zebra Unit"], charts.Select(chart => chart.Name));
        Assert.Equal(
            [
                new AssetMonth(MonthsAgo(2).ToString("yyyy-MM"), "-500.00", "0.00", "500.00"),
                new AssetMonth(MonthsAgo(1).ToString("yyyy-MM"), "700.00", "2000.00", "800.00"),
            ],
            charts[0].Months);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Debt_is_the_negative_latest_balance_of_an_expense_account_without_descriptions()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var loan = await CreateAccountAsync(client, "Loan");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(2), -200m, "Draw", 200m);
        await SeedTransactionAsync(fixture, loan, MonthsAgo(1), -150m, "Repay", 50m);
        await CreateQualifyingAssetAsync(client, "Flat", rent, loan);

        var charts = (await ReadAsync(client)).Assets;

        Assert.Equal("-150.00", Assert.Single(charts).Debt);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_positive_balance_is_no_debt()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var loan = await CreateAccountAsync(client, "Loan");
        await SeedTransactionAsync(fixture, loan, MonthsAgo(1), 75m, "Credit", 75m);
        await CreateQualifyingAssetAsync(client, "Flat", rent, loan);

        var charts = (await ReadAsync(client)).Assets;

        Assert.Equal("0.00", Assert.Single(charts).Debt);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_response_carries_only_the_contract_fields()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var bills = await CreateAccountAsync(client, "Bills out");
        await SeedTransactionAsync(fixture, bills, MonthsAgo(1), null, "Plumber", 5m);
        await CreateQualifyingAssetAsync(client, "Flat", rent, bills);

        using var body = JsonDocument.Parse(await client.GetStringAsync(Url(Today)));

        Assert.Equal(["assets"], body.RootElement.EnumerateObject().Select(property => property.Name));
        var asset = Assert.Single(body.RootElement.GetProperty("assets").EnumerateArray());
        Assert.Equal(
            ["name", "currencyCode", "latestValuation", "months", "debt"],
            asset.EnumerateObject().Select(property => property.Name));
        Assert.Equal(
            ["value", "valuationDate"],
            asset.GetProperty("latestValuation").EnumerateObject().Select(property => property.Name));
        var month = Assert.Single(asset.GetProperty("months").EnumerateArray());
        Assert.Equal(
            ["month", "position", "income", "expense"],
            month.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Only_the_callers_assets_have_a_net_position_chart()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(other, "Rent in");
        var bills = await CreateAccountAsync(other, "Bills out");
        await SeedTransactionAsync(fixture, bills, MonthsAgo(1), null, "Plumber", 999m);
        await CreateQualifyingAssetAsync(other, "Theirs", rent, bills);

        Assert.Empty((await ReadAsync(client)).Assets);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Transactions_in_another_currency_account_are_not_counted()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var bills = await CreateAccountAsync(client, "Bills out");
        var yen = await CreateAccountAsync(client, "Yen out", "JPY");
        await SeedTransactionAsync(fixture, bills, MonthsAgo(1), null, "Plumber", 5m);
        await SeedTransactionAsync(fixture, yen, MonthsAgo(1), null, "Plumber", 5000m);
        var created = await CreateQualifyingAssetAsync(client, "Flat", rent, bills);
        await AssetTestSupport.SaveRulesAsync(
            client,
            created,
            [AssetTestSupport.Income(rent, "Rent")],
            [AssetTestSupport.Expense(bills), AssetTestSupport.Expense(yen)]);

        var month = Assert.Single(Assert.Single((await ReadAsync(client)).Assets).Months);

        Assert.Equal("5.00", month.Expense);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_an_assets_only_expense_account_removes_its_chart()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var bills = await CreateAccountAsync(client, "Bills out");
        await SeedTransactionAsync(fixture, bills, MonthsAgo(1), null, "Plumber", 5m);
        await CreateQualifyingAssetAsync(client, "Flat", rent, bills);
        Assert.Single((await ReadAsync(client)).Assets);

        using var deleted = await SendAsync(client, HttpMethod.Delete, $"/api/accounts/{bills}", null);
        Assert.True(deleted.IsSuccessStatusCode);

        Assert.Empty((await ReadAsync(client)).Assets);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_latest_valuation_is_the_latest_by_date_whatever_the_order()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await CreateAccountAsync(client, "Rent in");
        var bills = await CreateAccountAsync(client, "Bills out");
        await CreateQualifyingAssetAsync(
            client,
            "Flat",
            rent,
            bills,
            (420_000m, MonthsAgo(2)),
            (400_000m, MonthsAgo(4)));

        var chart = Assert.Single((await ReadAsync(client)).Assets);

        Assert.Equal(new Latest("420000.00", MonthsAgo(2).ToString("yyyy-MM-dd")), chart.LatestValuation);
        Assert.Empty(chart.Months);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?asOf=nope")]
    [InlineData("?asOf=2000-01-01")]
    [Trait("Category", "SqlServer")]
    public async Task A_bad_as_of_is_400_naming_the_field(string query)
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await client.GetAsync($"/api/dashboard/properties{query}");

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

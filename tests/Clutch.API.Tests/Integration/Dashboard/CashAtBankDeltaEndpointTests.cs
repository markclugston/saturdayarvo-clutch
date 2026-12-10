using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class CashAtBankDeltaEndpointTests(SqlServerFixture fixture)
{
    private sealed record Response(List<Chart> Charts);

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
    public async Task The_response_carries_only_charts_and_no_account_data()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client, "Everyday");
        await SeedTransactionAsync(fixture, accountId, MonthsAgo(2), 100m);

        using var body = JsonDocument.Parse(await client.GetStringAsync(Url(Today)));

        Assert.Equal(["charts"], body.RootElement.EnumerateObject().Select(property => property.Name));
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

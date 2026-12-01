using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Imports.ImportOrderTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Mortgages;

[Collection(SqlServerCollection.Name)]
public sealed class PeriodBalancesTests(SqlServerFixture fixture)
{
    private sealed record BalancesDto(
        string CurrencyCode,
        int PeriodCount,
        List<string?> Balances,
        List<string> Payments);

    private Task SeedAsync(
        Guid accountId,
        DateOnly date,
        decimal? balance,
        decimal amount,
        TransactionDirection direction) =>
        SeedTransactionAsync(fixture, accountId, date, balance, amount: amount, direction: direction);

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string query) =>
        await client.GetAsync($"/api/mortgages/period-balances?{query}");

    private static string Schedule(string disbursal = "2026-01-01", string frequency = "Monthly", int duration = 6) =>
        $"disbursalDate={disbursal}&frequency={frequency}&duration={duration}";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Balances_are_end_of_day_values_on_each_period_date_in_minor_units()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), 1000m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 2, 1), 950m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 2, 2), 900.5m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 2, 3), 800m);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal("AUD", body.CurrencyCode);
        Assert.Equal(6, body.PeriodCount);
        // 041 FR-004: 1 Feb 2026 is a Sunday, so period 1 is dated Monday 2 Feb (end of that day: 900.50; 3 Feb is
        // ignored). Period 2 is dated 2 Mar and shows the latest transaction (3 Feb); later periods omitted.
        Assert.Equal<string?>(["900.50", "800.00"], body.Balances);
    }

    // Payment N is the disbursal date plus N intervals (022 FR-007): 9999-12-10 + 3 weeks = 9999-12-31.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_duration_limit_accepts_the_last_payment_on_31_Dec_9999_and_refuses_one_more()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var accepted = await GetAsync(client, $"accountId={accountId}&{Schedule("9999-12-10", "Weekly", 3)}");
        using var refused = await GetAsync(client, $"accountId={accountId}&{Schedule("9999-12-10", "Weekly", 4)}");

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(3, (await accepted.Content.ReadFromJsonAsync<BalancesDto>())!.PeriodCount);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(
            "The final repayment date would be later than 31 Dec 9999",
            (await ProblemAsync(refused)).Errors!["duration"][0]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_mortgage_saved_under_the_old_rule_past_31_Dec_9999_is_refused_with_the_duration_message()
    {
        using var late = fixture.Factory.WithWebHostBuilder(
            builder => MortgageCreateTests.UseClock(builder, MortgageCreateTests.LateClock));
        using var client = await SignedInClientAsync(late);
        var accountId = await CreateAccountAsync(client);
        var created = await CreateAsync(client, MortgageCreateTests.LateWeeklyBody("Old rule loan", duration: 3));
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            // Duration 4 was valid under the old rule (9999-12-10 + 3 weeks); seeded past validation.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Mortgages
                .Where(mortgage => mortgage.Id == created.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(mortgage => mortgage.Duration, 4));
        }

        var saved = Assert.Single(await ListAsync(client));
        using var response = await GetAsync(
            client,
            $"accountId={accountId}&{Schedule(saved.DisbursalDate, saved.PaymentFrequency, saved.Duration)}");

        Assert.Equal(4, saved.Duration);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "The final repayment date would be later than 31 Dec 9999",
            (await ProblemAsync(response)).Errors!["duration"][0]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_period_end_balance_is_the_chronologically_last_transaction_of_the_day()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var day = new DateOnly(2026, 1, 31);
        await SeedTransactionAsync(fixture, accountId, day, 1000m);
        await SeedTransactionAsync(fixture, accountId, day, 900m);
        await SeedTransactionAsync(fixture, accountId, day, 800m);
        // Ids that sort against the sequence, so an Id tiebreak would pick the wrong row.
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rows = await db.Transactions
                .AsNoTracking()
                .Where(transaction => transaction.AccountId == accountId)
                .OrderBy(transaction => transaction.Sequence)
                .Select(transaction => transaction.Id)
                .ToListAsync();
            var targets = new[]
            {
                Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                Guid.Parse("80000000-0000-0000-0000-000000000000"),
                Guid.Parse("00000000-0000-0000-0000-000000000001"),
            };
            for (var index = 0; index < rows.Count; index++)
            {
                var current = rows[index];
                var target = targets[index];
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Transactions SET Id = {target} WHERE Id = {current}");
            }
        }

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal<string?>(["800.00"], body.Balances);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_newest_first_import_shows_the_chronologically_last_balance_at_period_end()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        // Top to bottom 800, 900, 1,000: the file runs newest first, so 800 is the day's last.
        await ImportAsync(
            client,
            accountId,
            Csv(
                ("2026-01-31", "r1", "1", "800"),
                ("2026-01-31", "r2", "1", "900"),
                ("2026-01-31", "r3", "1", "1000")));

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal<string?>(["800.00"], body.Balances);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_debt_stored_as_negative_shows_positive_and_goes_negative_only_after_crossing_zero()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), -1000m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 2, 5), -200m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 3, 5), 50m);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal<string?>(["1000.00", "200.00", "-50.00"], body.Balances);
    }

    // 042 FR-001: a debt stored as negative is reduced by Incoming transactions, with or without a balance.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Payments_total_the_incoming_amounts_of_each_period_for_a_debt_stored_as_negative()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedAsync(accountId, new DateOnly(2026, 1, 10), -1000m, 1000m, TransactionDirection.Outgoing);
        // Period 1 ends Monday 2 Feb.
        await SeedAsync(accountId, new DateOnly(2026, 2, 2), -900m, 100m, TransactionDirection.Incoming);
        await SeedAsync(accountId, new DateOnly(2026, 2, 3), null, 40.25m, TransactionDirection.Incoming);
        await SeedAsync(accountId, new DateOnly(2026, 3, 2), -839.75m, 20m, TransactionDirection.Incoming);
        await SeedAsync(accountId, new DateOnly(2026, 3, 2), -844.75m, 5m, TransactionDirection.Outgoing);
        await SeedAsync(accountId, new DateOnly(2026, 5, 4), -849.75m, 5m, TransactionDirection.Outgoing);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        // Period 3 (3 Mar to 1 Apr) repeats the latest balance; period 4 ends 1 May; period 5 ends 1 Jun.
        Assert.Equal<string?>(["900.00", "844.75", "844.75", "844.75", "849.75"], body.Balances);
        Assert.Equal(["100.00", "60.25", "0.00", "0.00", "0.00"], body.Payments);
    }

    // 042 FR-001: balances stored as positive are reduced by Outgoing transactions.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Payments_total_the_outgoing_amounts_for_balances_stored_as_positive()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedAsync(accountId, new DateOnly(2026, 1, 10), 1000m, 1000m, TransactionDirection.Incoming);
        await SeedAsync(accountId, new DateOnly(2026, 2, 10), 900m, 100m, TransactionDirection.Outgoing);
        await SeedAsync(accountId, new DateOnly(2026, 2, 20), 850m, 50m, TransactionDirection.Outgoing);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal<string?>(["1000.00", "850.00"], body.Balances);
        Assert.Equal(["0.00", "150.00"], body.Payments);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_foreign_or_unknown_account_is_404()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var foreign = await CreateAccountAsync(other);
        await SeedAsync(foreign, new DateOnly(2026, 1, 10), -100m, 50m, TransactionDirection.Incoming);

        foreach (var id in new[] { foreign, Guid.NewGuid() })
        {
            using var response = await GetAsync(client, $"accountId={id}&{Schedule()}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("Account not found.", (await ProblemAsync(response)).Title);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_account_without_balance_bearing_transactions_returns_blank_cells()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), null);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Empty(body.Balances);
        Assert.Empty(body.Payments);
        Assert.Equal(6, body.PeriodCount);
    }

    [Theory]
    [InlineData("disbursalDate=2026-01-01", "frequency", "duration")]
    [InlineData("frequency=Monthly&duration=5", "disbursalDate")]
    [InlineData("disbursalDate=2026-13-01&frequency=Daily&duration=0", "disbursalDate", "frequency", "duration")]
    [InlineData("disbursalDate=2026-01-01&frequency=Monthly&duration=1.5", "duration")]
    [Trait("Category", "SqlServer")]
    public async Task Partial_or_invalid_schedule_values_are_400_with_field_keys(string query, params string[] keys)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await GetAsync(client, $"accountId={accountId}&{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(keys.Order(), (await ProblemAsync(response)).Errors!.Keys.Order());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_missing_or_malformed_account_id_is_a_400_account_id_error()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await GetAsync(client, "accountId=nope");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("accountId", (await ProblemAsync(response)).Errors!.Keys);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_response_is_bounded_by_the_history_not_by_a_huge_duration()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), 10m);

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule(frequency: "Weekly", duration: 100000)}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal(100000, body.PeriodCount);
        Assert.True(body.Balances.Count <= 3);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signed_out_requests_are_unauthorized()
    {
        using var anonymous = CreateClient(fixture.Factory);

        using var response = await GetAsync(anonymous, $"accountId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Fallback_starts_at_the_first_balance_bearing_transaction_anchors_the_day_and_ends_at_the_latest()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2025, 12, 1), null);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 31), 500m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 3, 15), 400m);
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 6, 1), null);

        using var response = await GetAsync(client, $"accountId={accountId}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        // Periods: [31 Jan, 27 Feb], [28 Feb, 30 Mar], and none after 15 Mar (the latest balance-bearing date).
        Assert.Equal(2, body.PeriodCount);
        Assert.Equal<string?>(["500.00", "400.00"], body.Balances);
        // 042: no payment totals in the monthly fallback.
        Assert.Empty(body.Payments);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Fallback_has_zero_periods_when_there_are_no_balance_bearing_transactions()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await GetAsync(client, $"accountId={accountId}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal(0, body.PeriodCount);
        Assert.Empty(body.Balances);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Same_day_transactions_use_the_last_by_sequence_like_the_transactions_list()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var day = new DateOnly(2026, 1, 10);
        await SeedTransactionAsync(fixture, accountId, day, 1m);
        await SeedTransactionAsync(fixture, accountId, day, 2m);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var expected = await db.Transactions
            .Where(transaction => transaction.AccountId == accountId)
            .OrderByDescending(transaction => transaction.TransactionDate)
            .ThenByDescending(transaction => transaction.Sequence)
            .Select(transaction => transaction.Balance)
            .FirstAsync();

        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule()}");

        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal($"{expected:F2}", body.Balances[0]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_360_period_mortgage_with_10000_transactions_responds_in_under_2_seconds()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(Clutch.API.Domain.Shared.Currency.TryGet("AUD", out var currency));
            var start = new DateOnly(2000, 1, 1);
            for (var index = 0; index < 10_000; index++)
            {
                Assert.True(Clutch.API.Domain.Transactions.Transaction.TryCreate(
                    accountId,
                    start.AddDays(index),
                    "Bulk",
                    1m,
                    Clutch.API.Domain.Transactions.TransactionDirection.Incoming,
                    100000m - index,
                    1,
                    currency!,
                    DateTimeOffset.UtcNow,
                    out var transaction));
                db.Transactions.Add(transaction!);
            }

            await db.SaveChangesAsync();
        }

        var stopwatch = Stopwatch.StartNew();
        using var response = await GetAsync(client, $"accountId={accountId}&{Schedule("2000-01-01", duration: 360)}");
        stopwatch.Stop();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Took {stopwatch.Elapsed.TotalMilliseconds:F0} ms.");
        var body = (await response.Content.ReadFromJsonAsync<BalancesDto>())!;
        Assert.Equal(360, body.PeriodCount);
    }
}

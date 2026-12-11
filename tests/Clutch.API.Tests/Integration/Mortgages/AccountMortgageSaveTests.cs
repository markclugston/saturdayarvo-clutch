using System.Net;
using System.Text;
using System.Text.Json;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Mortgages;

// GET and PUT /api/accounts/{accountId}/mortgage (specs/069-mortgage-details-on-account/contracts/mortgage-api.md).
[Collection(SqlServerCollection.Name)]
public sealed class AccountMortgageSaveTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_new_account_has_empty_details_at_version_0()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        var mortgage = await GetAsync(client, accountId);

        Assert.Equal(accountId, mortgage.AccountId);
        Assert.Null(mortgage.OpeningBalance);
        Assert.Null(mortgage.Duration);
        Assert.Null(mortgage.DisbursalDate);
        Assert.Null(mortgage.PaymentFrequency);
        Assert.Empty(mortgage.InterestRateChanges);
        Assert.Equal(0, mortgage.Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Save_returns_200_with_the_next_version_and_reload_shows_the_same_values()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        var saved = await SaveAsync(client, accountId, Body(version: 0));

        Assert.Equal(1, saved.Version);
        Assert.Equal(250000.5m, saved.OpeningBalance);
        Assert.Equal(360, saved.Duration);
        Assert.Equal("2000-01-01", saved.DisbursalDate);
        Assert.Equal("Monthly", saved.PaymentFrequency);
        var loaded = await GetAsync(client, accountId);
        Assert.Equal(saved.Version, loaded.Version);
        Assert.Equal(saved.OpeningBalance, loaded.OpeningBalance);
        Assert.Equal(
            [("2000-01-01", 5.25m)],
            loaded.InterestRateChanges.Select(change => (change.EffectiveDate, change.NewInterestRate)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_second_save_replaces_the_values_and_the_rate_change_set()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, first) = await CreateMortgageAccountAsync(client);

        var second = await SaveAsync(
            client,
            accountId,
            Body(
                openingBalance: 100m,
                duration: 12,
                rates: new[]
                {
                    new { newInterestRate = 6m, effectiveDate = "2000-03-04" },
                    new { newInterestRate = 4m, effectiveDate = "2000-01-01" },
                },
                version: first.Version));

        Assert.Equal(2, second.Version);
        Assert.Equal(100m, second.OpeningBalance);
        Assert.Equal(
            [("2000-01-01", 4m), ("2000-03-04", 6m)],
            (await GetAsync(client, accountId)).InterestRateChanges
                .Select(change => (change.EffectiveDate, change.NewInterestRate)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unchanged_body_still_returns_200_and_bumps_the_version()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, first) = await CreateMortgageAccountAsync(client);

        var second = await SaveAsync(client, accountId, Body(version: first.Version));

        Assert.Equal(2, second.Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_stale_version_is_a_409_mortgage_changed_and_changes_nothing()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, first) = await CreateMortgageAccountAsync(client);
        await SaveAsync(client, accountId, Body(version: first.Version));

        using var stale = await SendAsync(
            client, HttpMethod.Put, MortgagePath(accountId), Body(openingBalance: 5m, version: first.Version));

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.EndsWith("/mortgage-changed", (await ProblemAsync(stale)).Type);
        Assert.Equal(250000.5m, (await GetAsync(client, accountId)).OpeningBalance);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_puts_with_the_same_version_give_one_200_and_one_409()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, first) = await CreateMortgageAccountAsync(client);

        var statuses = await Task.WhenAll(Enumerable.Range(0, 2).Select(async index =>
        {
            using var response = await SendAsync(
                client,
                HttpMethod.Put,
                MortgagePath(accountId),
                Body(openingBalance: 100 + index, version: first.Version));
            return response.StatusCode;
        }));

        Assert.Single(statuses, status => status == HttpStatusCode.OK);
        Assert.Single(statuses, status => status == HttpStatusCode.Conflict);
        Assert.Equal(2, (await GetAsync(client, accountId)).Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_missing_version_is_a_400_on_the_version()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), Body());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("version", (await ProblemAsync(response)).Errors!.Keys);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_account_is_404_on_get_and_put_and_changes_nothing()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var (accountId, saved) = await CreateMortgageAccountAsync(owner);

        using var get = await other.GetAsync(MortgagePath(accountId));
        using var put = await SendAsync(other, HttpMethod.Put, MortgagePath(accountId), Body(version: saved.Version));
        using var unknown = await other.GetAsync(MortgagePath(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(saved.Version, (await GetAsync(owner, accountId)).Version);

        // A foreign account answers exactly as an unknown one; an owned account without details is 200.
        using var problem = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal("Account not found.", problem.RootElement.GetProperty("title").GetString());
        Assert.Equal(
            "The account does not exist or is not available to this user.",
            problem.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signed_out_is_401_and_a_missing_csrf_token_is_rejected()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(owner);

        using var anonymous = CreateClient(fixture.Factory);
        using var get = await anonymous.GetAsync(MortgagePath(accountId));
        using var signedOut = await SendAsync(anonymous, HttpMethod.Put, MortgagePath(accountId), Body(version: 0));
        using var noToken = await SendAsync(
            owner, HttpMethod.Put, MortgagePath(accountId), Body(version: 0), withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal(0, (await GetAsync(owner, accountId)).Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Badly_shaped_values_return_field_errors_and_save_nothing()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Put,
            MortgagePath(accountId),
            Body(openingBalance: 0m, duration: 0, disbursalDate: "nope", paymentFrequency: "Daily", version: 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ProblemAsync(response)).Errors!;
        Assert.Contains("openingBalance", errors.Keys);
        Assert.Contains("duration", errors.Keys);
        Assert.Contains("disbursalDate", errors.Keys);
        Assert.Contains("paymentFrequency", errors.Keys);
        Assert.DoesNotContain("name", errors.Keys);
        Assert.DoesNotContain("accountId", errors.Keys);
        Assert.Equal(0, (await GetAsync(client, accountId)).Version);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Sixty_one_rate_changes_are_rejected_and_sixty_are_accepted()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        object Rates(int count) => Enumerable.Range(0, count)
            .Select(index => new
            {
                newInterestRate = 5m,
                effectiveDate = new DateOnly(2000, 1, 1).AddDays(index).ToString("yyyy-MM-dd"),
            })
            .ToArray();

        using var tooMany = await SendAsync(
            client, HttpMethod.Put, MortgagePath(accountId), Body(rates: Rates(61), version: 0));
        var accepted = await SaveAsync(client, accountId, Body(rates: Rates(60), version: 0));

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("interestRateChanges", (await ProblemAsync(tooMany)).Errors!.Keys);
        Assert.Equal(60, accepted.InterestRateChanges.Count);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_body_over_32_KB_is_413_never_500()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var rates = Enumerable.Range(0, 10_000)
            .Select(_ => new { newInterestRate = 5m, effectiveDate = "2000-01-01" })
            .ToArray();

        using var response = await SendAsync(
            client, HttpMethod.Put, MortgagePath(accountId), Body(rates: rates, version: 0));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Disbursal_date_bound_uses_the_latest_time_zone()
    {
        var atTenUtc = new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);
        var beforeTenUtc = atTenUtc.AddMinutes(-1);
        var body = Body(
            disbursalDate: "2026-06-16",
            rates: new[] { new { newInterestRate = 5m, effectiveDate = "2026-06-16" } },
            version: 0);

        using (var early = fixture.Factory.WithWebHostBuilder(builder => UseClock(builder, new FixedTimeProvider(beforeTenUtc))))
        using (var client = await SignedInClientAsync(early))
        {
            var accountId = await CreateAccountAsync(client);
            using var response = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                "Enter a date that is not in the future",
                (await ProblemAsync(response)).Errors!["disbursalDate"][0]);
        }

        using (var late = fixture.Factory.WithWebHostBuilder(builder => UseClock(builder, new FixedTimeProvider(atTenUtc))))
        using (var client = await SignedInClientAsync(late))
        {
            var accountId = await CreateAccountAsync(client);
            using var response = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Duration_limit_accepts_the_last_payment_on_31_Dec_9999_and_refuses_one_more()
    {
        using var late = fixture.Factory.WithWebHostBuilder(builder => UseClock(builder, LateClock));
        using var client = await SignedInClientAsync(late);
        var accepted = await CreateAccountAsync(client, "Last payment");
        var refused = await CreateAccountAsync(client, "One too many");

        await SaveAsync(client, accepted, LateWeeklyBody(duration: 3));
        using var response = await SendAsync(client, HttpMethod.Put, MortgagePath(refused), LateWeeklyBody(duration: 4));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "The final repayment date would be later than 31 Dec 9999",
            (await ProblemAsync(response)).Errors!["duration"][0]);
    }

    [Theory]
    [InlineData("2029-12-31", true)]
    [InlineData("2030-01-01", true)]
    [InlineData("2030-01-02", false)]
    [Trait("Category", "SqlServer")]
    public async Task Effective_date_range_ends_on_the_final_repayment_date(string effectiveDate, bool accepted)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await CreateAccountAsync(client);
        var body = Body(
            duration: 360,
            rates: new[]
            {
                new { newInterestRate = 5m, effectiveDate = "2000-01-01" },
                new { newInterestRate = 6m, effectiveDate },
            },
            version: 0);

        using var response = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), body);

        Assert.Equal(accepted ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_mortgage_save_does_not_change_the_account_description_or_its_other_values()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (accountId, _) = await CreateMortgageAccountAsync(client, "Keep my description");

        using var response = await client.GetAsync("/api/accounts");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Contains("Keep my description", text, StringComparison.Ordinal);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = await db.Accounts.AsNoTracking().SingleAsync(item => item.Id == accountId);
        Assert.True(account.HasMortgageDetails);
        Assert.Equal(1, account.MortgageVersion);
    }
}

using System.Net;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Mortgages;

[Collection(SqlServerCollection.Name)]
public sealed class MortgageListTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Anonymous_request_is_unauthorized()
    {
        using var client = CreateClient(fixture.Factory);
        using var response = await client.GetAsync("/api/mortgages");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task List_is_owner_only_ordered_by_account_description_then_id_with_rate_changes_by_date()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        await CreateMortgageAccountAsync(owner, "Zebra loan");
        await CreateMortgageAccountAsync(
            owner,
            "Alpha loan",
            Body(
                rates: new[]
                {
                    new { newInterestRate = 7m, effectiveDate = "2001-01-01" },
                    new { newInterestRate = 5m, effectiveDate = "2000-01-01" },
                    new { newInterestRate = 6m, effectiveDate = "2000-06-01" },
                },
                version: 0));
        await CreateMortgageAccountAsync(other, "Not yours");

        var list = await ListAsync(owner);

        Assert.Equal(["Alpha loan", "Zebra loan"], list.Select(item => item.AccountName));
        Assert.Equal(
            ["2000-01-01", "2000-06-01", "2001-01-01"],
            list[0].InterestRateChanges.Select(change => change.EffectiveDate));
        Assert.Equal([5m, 6m, 7m], list[0].InterestRateChanges.Select(change => change.NewInterestRate));
        Assert.All(list, item => Assert.Equal(1, item.Version));
        Assert.Equal(["Not yours"], (await ListAsync(other)).Select(item => item.AccountName));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Accounts_with_no_details_or_no_rate_changes_are_left_out()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAccountAsync(client, "Plain account");
        var (noRates, _) = await CreateMortgageAccountAsync(client, "No rates");
        var (complete, _) = await CreateMortgageAccountAsync(client, "Complete");
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            // A migrated row can lack rate changes; saved data never does.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.MortgageInterestRateChanges.Where(change => change.AccountId == noRates).ExecuteDeleteAsync();
        }

        var list = await ListAsync(client);

        Assert.Equal(complete, Assert.Single(list).AccountId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Equal_descriptions_are_ordered_by_account_id()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var (first, _) = await CreateMortgageAccountAsync(client, "Same");
        var (second, _) = await CreateMortgageAccountAsync(client, "Same");

        var list = await ListAsync(client);

        // The database's id order (SQL Server compares uniqueidentifiers differently from .NET).
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var expected = await db.Accounts
            .Where(account => account.Id == first || account.Id == second)
            .OrderBy(account => account.Id)
            .Select(account => account.Id)
            .ToListAsync();
        Assert.Equal(expected, list.Select(item => item.AccountId));
    }
}

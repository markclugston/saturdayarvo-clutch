using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetReviewSummaryTests(SqlServerFixture fixture)
{
    private static readonly DateOnly November = new(2026, 11, 14);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requires_authentication()
    {
        using var client = CreateClient(fixture.Factory);
        using var response = await client.GetAsync("/api/budget-review?month=2026-11");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("")]
    [InlineData("2026-13")]
    [InlineData("2026-11-01")]
    [InlineData("November")]
    public async Task Invalid_month_names_the_month_field(string month)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var response = await client.GetAsync($"/api/budget-review?month={month}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();
        Assert.Equal(["Enter a month as YYYY-MM."], problem!.Errors!["month"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rolls_outgoing_spend_up_the_tree_across_accounts_and_lists_zero_nodes()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var groceries = await CreateNodeAsync(client, "Groceries", food.Id);
        var produce = await CreateNodeAsync(client, "Produce", groceries.Id);
        var home = await CreateNodeAsync(client, "Home");
        var everyday = await CreateAccountAsync(client, "Everyday");
        var card = await CreateAccountAsync(client, "Card");

        await SeedAsync(fixture, everyday, November, 100m, categoryId: groceries.Id);
        await SeedAsync(fixture, card, November, 25.5m, categoryId: produce.Id);
        await SeedAsync(fixture, card, November, 10m, categoryId: food.Id);
        await SeedAsync(fixture, everyday, November, 7m);
        // Incoming and other months are left out.
        await SeedAsync(fixture, everyday, November, 500m, direction: TransactionDirection.Incoming, categoryId: food.Id);
        await SeedAsync(fixture, everyday, new DateOnly(2026, 10, 31), 40m, categoryId: food.Id);
        await SeedAsync(fixture, everyday, new DateOnly(2026, 12, 1), 40m, categoryId: food.Id);

        var summary = await SummaryAsync(client, "2026-11");

        Assert.Equal("2026-11", summary.Month);
        Assert.Equal(["Food", "Groceries", "Produce", "Home"], summary.Categories.Select(item => item.Name));
        var foodRow = summary.Categories[0];
        Assert.Equal(("10.00", 1, "135.50", 3), (Fixed(foodRow.OwnTotal), foodRow.OwnCount, Fixed(foodRow.Total), foodRow.Count));
        Assert.Equal("125.50", Fixed(summary.Categories[1].Total));
        Assert.Equal("25.50", Fixed(summary.Categories[2].Total));
        Assert.Equal(("0.00", 0), (Fixed(summary.Categories[3].Total), summary.Categories[3].Count));
        Assert.Equal(("7.00", 1), (Fixed(summary.Unallocated.Total), summary.Unallocated.Count));
        Assert.Equal(home.Id, summary.Categories[3].Id);
        Assert.All(summary.Categories, item => Assert.Null(item.Budget));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Is_scoped_to_the_owner()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(owner, "Food");
        var account = await CreateAccountAsync(owner, "Mine");
        await SeedAsync(fixture, account, November, 80m, categoryId: food.Id);

        var summary = await SummaryAsync(other, "2026-11");

        Assert.Empty(summary.Categories);
        Assert.Equal(0, summary.Unallocated.Count);
    }
}

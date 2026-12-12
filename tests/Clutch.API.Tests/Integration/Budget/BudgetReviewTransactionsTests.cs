using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetReviewTransactionsTests(SqlServerFixture fixture)
{
    private static readonly DateOnly November = new(2026, 11, 14);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requires_authentication()
    {
        using var client = CreateClient(fixture.Factory);
        using var response = await client.GetAsync("/api/budget-review/transactions?month=2026-11&category=unallocated");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Lists_only_the_categorys_own_transactions_newest_first_without_incoming()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var children = await CreateNodeAsync(client, "Children");
        var parties = await CreateNodeAsync(client, "Birthday Presents & Party", children.Id);
        var account = await CreateAccountAsync(client, "Everyday");
        var older = await SeedAsync(fixture, account, new DateOnly(2026, 11, 2), 5m, "Older", categoryId: children.Id);
        var sameDayFirst = await SeedAsync(fixture, account, November, 6m, "First", categoryId: children.Id);
        var sameDaySecond = await SeedAsync(fixture, account, November, 7m, "Second", categoryId: children.Id);
        var party = await SeedAsync(fixture, account, November, 9m, "Cake", categoryId: parties.Id);
        await SeedAsync(fixture, account, November, 99m, "Refund", TransactionDirection.Incoming, children.Id);
        await SeedAsync(fixture, account, new DateOnly(2026, 10, 30), 11m, "Last month", categoryId: children.Id);

        var items = await TransactionsAsync(client, "2026-11", children.Id.ToString());

        Assert.Equal([sameDaySecond, sameDayFirst, older], items.Select(item => item.Id));
        Assert.Equal(["Second", "First", "Older"], items.Select(item => item.Description));
        Assert.All(items, item => Assert.Equal("Everyday", item.AccountDescription));
        Assert.All(items, item => Assert.Equal(children.Id, item.CategoryId));
        Assert.Equal("2026-11-14", items[0].TransactionDate);

        var subcategory = await TransactionsAsync(client, "2026-11", parties.Id.ToString());
        Assert.Equal(party, Assert.Single(subcategory).Id);

        // The parent's totals still include the subcategory's spend.
        var summary = await SummaryAsync(client, "2026-11");
        var parent = summary.Categories.Single(category => category.Id == children.Id);
        Assert.Equal((4, 3), (parent.Count, parent.OwnCount));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Unallocated_lists_transactions_without_a_category()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var loose = await SeedAsync(fixture, account, November, 3m, "Loose");
        await SeedAsync(fixture, account, November, 4m, "Sorted", categoryId: food.Id);

        var items = await TransactionsAsync(client, "2026-11", "unallocated");

        var item = Assert.Single(items);
        Assert.Equal(loose, item.Id);
        Assert.Null(item.CategoryId);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("month=2026-13&category=unallocated", "month")]
    [InlineData("month=2026-11&category=nonsense", "category")]
    [InlineData("month=2026-11", "category")]
    public async Task Invalid_values_name_their_field(string query, string field)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var response = await client.GetAsync($"/api/budget-review/transactions?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();
        Assert.Contains(field, problem!.Errors!.Keys);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_category_that_is_not_the_owners_is_not_found()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(owner, "Food");

        using var response = await other.GetAsync($"/api/budget-review/transactions?month=2026-11&category={food.Id}");
        using var missing = await owner.GetAsync($"/api/budget-review/transactions?month=2026-11&category={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}

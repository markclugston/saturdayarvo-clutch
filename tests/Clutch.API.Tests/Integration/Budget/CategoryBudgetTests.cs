using System.Net;
using System.Net.Http.Json;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class CategoryBudgetTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_budget_applies_to_every_month_and_changes_are_audited()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var path = $"/api/budget-review/budgets/{food.Id}";

        using var set = await SendAsync(client, HttpMethod.Put, path, new { amount = "1600.00" });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var saved = await set.Content.ReadFromJsonAsync<BudgetDto>();
        Assert.Equal((food.Id, "1600.00"), (saved!.CategoryId, Fixed(saved.Amount)));

        using var change = await SendAsync(client, HttpMethod.Put, path, new { amount = "1700" });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        foreach (var month in new[] { "2025-01", "2026-11", "2026-12" })
        {
            Assert.Equal("1700.00", Fixed((await SummaryAsync(client, month)).Categories.Single().Budget!));
        }

        using var clear = await SendAsync(client, HttpMethod.Delete, path, null);
        Assert.Equal(HttpStatusCode.NoContent, clear.StatusCode);
        using var clearAgain = await SendAsync(client, HttpMethod.Delete, path, null);
        Assert.Equal(HttpStatusCode.NoContent, clearAgain.StatusCode);
        Assert.Null((await SummaryAsync(client, "2026-11")).Categories.Single().Budget);

        var setEvents = await AuditDescriptionsAsync(fixture, "CategoryBudgetSet");
        var clearEvents = await AuditDescriptionsAsync(fixture, "CategoryBudgetClear");
        Assert.Contains(setEvents, text => text.Contains("Food") && text.Contains("none") && text.Contains("1600"));
        Assert.Contains(setEvents, text => text.Contains("1600") && text.Contains("1700"));
        Assert.Contains(clearEvents, text => text.Contains("Food") && text.Contains("1700"));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("-1", "Enter a budget of 0 or more.")]
    [InlineData("1.234", "Enter a budget with at most 2 decimal places.")]
    [InlineData("1000000000000", "Enter a budget up to 999,999,999,999.99.")]
    [InlineData("abc", "Enter a budget amount.")]
    public async Task Invalid_amounts_name_the_amount_field(string amount, string message)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");

        using var response = await SendAsync(client, HttpMethod.Put, $"/api/budget-review/budgets/{food.Id}", new { amount });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();
        Assert.Equal([message], problem!.Errors!["amount"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Unallocated_and_foreign_categories_are_not_found()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(owner, "Food");

        using var unallocated = await SendAsync(owner, HttpMethod.Put, "/api/budget-review/budgets/unallocated", new { amount = "5" });
        using var foreign = await SendAsync(other, HttpMethod.Put, $"/api/budget-review/budgets/{food.Id}", new { amount = "5" });
        using var foreignClear = await SendAsync(other, HttpMethod.Delete, $"/api/budget-review/budgets/{food.Id}", null);

        Assert.Equal(HttpStatusCode.NotFound, unallocated.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignClear.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_the_category_removes_its_budget()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        using var set = await SendAsync(client, HttpMethod.Put, $"/api/budget-review/budgets/{food.Id}", new { amount = "10" });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);

        using var delete = await SendAsync(client, HttpMethod.Delete, $"/api/category-nodes/{food.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Clutch.API.Infrastructure.Persistence.AppDbContext>();
        Assert.False(await db.CategoryBudgets.AnyAsync(budget => budget.CategoryNodeId == food.Id));
    }
}

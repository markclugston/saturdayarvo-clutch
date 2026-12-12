using System.Net;
using System.Net.Http.Json;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class AllocationTests(SqlServerFixture fixture)
{
    private static readonly DateOnly November = new(2026, 11, 14);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requires_authentication()
    {
        using var client = CreateClient(fixture.Factory);
        using var response = await SendAsync(client, HttpMethod.Put, "/api/budget-review/allocations", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Moves_a_transaction_persists_it_and_writes_one_audit_row()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var transport = await CreateNodeAsync(client, "Transport");
        var fuel = await CreateNodeAsync(client, "Fuel", transport.Id);
        var account = await CreateAccountAsync(client, "Everyday");
        var id = await SeedAsync(fixture, account, November, 56.4m, "SERVO 4412");

        using var response = await AllocateAsync(client, new[] { id }, fuel.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ChangedDto>();
        Assert.Equal(new ChangedDto(1, 0), result);
        Assert.Equal(fuel.Id, await AllocationOfAsync(fixture, id));
        var summary = await SummaryAsync(client, "2026-11");
        Assert.Equal(0, summary.Unallocated.Count);
        Assert.Equal("56.40", Fixed(summary.Categories.Single(item => item.Id == transport.Id).Total));
        var audit = Assert.Single(await AuditDescriptionsAsync(fixture, "TransactionAllocate"), text => text.Contains("SERVO 4412"));
        Assert.Contains("Transport > Fuel", audit);
        Assert.Contains("Unallocated", audit);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Allocating_to_the_current_category_changes_nothing_and_writes_no_audit_row()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var id = await SeedAsync(fixture, account, November, 5m, "NOOP ITEM", categoryId: food.Id);

        using var response = await AllocateAsync(client, new[] { id }, food.Id);

        Assert.Equal(new ChangedDto(0, 1), await response.Content.ReadFromJsonAsync<ChangedDto>());
        Assert.DoesNotContain(await AuditDescriptionsAsync(fixture, "TransactionAllocate"), text => text.Contains("NOOP ITEM"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Allocating_to_unallocated_clears_the_category()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var id = await SeedAsync(fixture, account, November, 5m, categoryId: food.Id);

        using var response = await AllocateAsync(client, new[] { id }, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await AllocationOfAsync(fixture, id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_owners_transaction_or_category_is_not_found_and_nothing_changes()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(owner, "Food");
        var theirs = await CreateNodeAsync(other, "Theirs");
        var account = await CreateAccountAsync(owner, "Mine");
        var mine = await SeedAsync(fixture, account, November, 5m);

        using var foreignTransaction = await AllocateAsync(other, new[] { mine }, theirs.Id);
        using var foreignCategory = await AllocateAsync(owner, new[] { mine }, theirs.Id);
        using var missingTransaction = await AllocateAsync(owner, new[] { Guid.NewGuid() }, food.Id);

        Assert.Equal(HttpStatusCode.NotFound, foreignTransaction.StatusCode);
        var transactionProblem = await foreignTransaction.Content.ReadFromJsonAsync<ProblemDto>();
        Assert.Equal(
            [$"Transaction {mine} does not exist or is not available to this user."],
            transactionProblem!.Errors!["transactionIds"]);
        Assert.Equal(HttpStatusCode.NotFound, foreignCategory.StatusCode);
        var categoryProblem = await foreignCategory.Content.ReadFromJsonAsync<ProblemDto>();
        Assert.Equal(
            ["The category does not exist or is not available to this user."],
            categoryProblem!.Errors!["categoryId"]);
        Assert.Equal(HttpStatusCode.NotFound, missingTransaction.StatusCode);
        Assert.Null(await AllocationOfAsync(fixture, mine));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Validation_names_the_failing_field()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var id = Guid.NewGuid();

        using var none = await AllocateAsync(client, Array.Empty<Guid>(), null);
        using var duplicates = await AllocateAsync(client, new[] { id, id }, null);
        using var wrongType = await SendAsync(
            client, HttpMethod.Put, "/api/budget-review/allocations", new { transactionIds = "x", categoryId = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(
            ["Select at least one transaction."],
            (await none.Content.ReadFromJsonAsync<ProblemDto>())!.Errors!["transactionIds"]);
        Assert.Equal(
            ["Each transaction can be selected once."],
            (await duplicates.Content.ReadFromJsonAsync<ProblemDto>())!.Errors!["transactionIds"]);
        Assert.Equal(HttpStatusCode.BadRequest, wrongType.StatusCode);
        var errors = (await wrongType.Content.ReadFromJsonAsync<ProblemDto>())!.Errors!;
        Assert.Contains("transactionIds", errors.Keys);
        Assert.Contains("categoryId", errors.Keys);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_deleted_category_leaves_its_transactions_unallocated_and_they_can_be_moved_out()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var home = await CreateNodeAsync(client, "Home");
        var account = await CreateAccountAsync(client, "Everyday");
        var id = await SeedAsync(fixture, account, November, 12m, categoryId: food.Id);

        using var delete = await SendAsync(client, HttpMethod.Delete, $"/api/category-nodes/{food.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        Assert.Null(await AllocationOfAsync(fixture, id));
        Assert.Equal(1, (await SummaryAsync(client, "2026-11")).Unallocated.Count);
        using var move = await AllocateAsync(client, new[] { id }, home.Id);
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal(home.Id, await AllocationOfAsync(fixture, id));
    }
}

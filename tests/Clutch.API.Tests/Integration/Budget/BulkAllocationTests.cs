using System.Net;
using System.Net.Http.Json;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class BulkAllocationTests(SqlServerFixture fixture)
{
    private static readonly DateOnly November = new(2026, 11, 14);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Moves_mixed_sources_and_counts_changed_and_unchanged()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var home = await CreateNodeAsync(client, "Home");
        var target = await CreateNodeAsync(client, "Target");
        var account = await CreateAccountAsync(client, "Everyday");
        var a = await SeedAsync(fixture, account, November, 1m, "BULK A", categoryId: food.Id);
        var b = await SeedAsync(fixture, account, November, 2m, "BULK B", categoryId: home.Id);
        var c = await SeedAsync(fixture, account, November, 3m, "BULK C");
        var d = await SeedAsync(fixture, account, November, 4m, "BULK D", categoryId: target.Id);

        using var response = await AllocateAsync(client, new[] { a, b, c, d }, target.Id);

        Assert.Equal(new ChangedDto(3, 1), await response.Content.ReadFromJsonAsync<ChangedDto>());
        foreach (var id in new[] { a, b, c, d })
        {
            Assert.Equal(target.Id, await AllocationOfAsync(fixture, id));
        }

        Assert.Equal(3, (await AuditDescriptionsAsync(fixture, "TransactionAllocate")).Count(text => text.Contains("BULK ") && !text.Contains("BULK D")));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Is_all_or_none_and_lists_every_failing_id()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Mine");
        var theirAccount = await CreateAccountAsync(other, "Theirs");
        var mine = await SeedAsync(fixture, account, November, 1m);
        var theirs = await SeedAsync(fixture, theirAccount, November, 1m);
        var missing = Guid.NewGuid();

        using var response = await AllocateAsync(client, new[] { mine, theirs, missing }, food.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var messages = (await response.Content.ReadFromJsonAsync<ProblemDto>())!.Errors!["transactionIds"];
        Assert.Equal(2, messages.Length);
        Assert.Contains($"Transaction {theirs} does not exist or is not available to this user.", messages);
        Assert.Contains($"Transaction {missing} does not exist or is not available to this user.", messages);
        Assert.Null(await AllocationOfAsync(fixture, mine));
        Assert.Null(await AllocationOfAsync(fixture, theirs));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Accepts_500_and_refuses_more_than_500()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var tooMany = await AllocateAsync(client, Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToArray(), null);

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(
            ["Select 500 or fewer transactions."],
            (await tooMany.Content.ReadFromJsonAsync<ProblemDto>())!.Errors!["transactionIds"]);

        // 500 unknown ids fit in the body limit and fail only as not found.
        using var fiveHundred = await AllocateAsync(client, Enumerable.Range(0, 500).Select(_ => Guid.NewGuid()).ToArray(), null);
        Assert.Equal(HttpStatusCode.NotFound, fiveHundred.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_body_over_the_limit_is_refused()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var padding = new string('x', 40 * 1024);

        using var response = await SendAsync(
            client, HttpMethod.Put, "/api/budget-review/allocations", new { transactionIds = Array.Empty<Guid>(), padding });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

    // 075 FR-020, FR-021, SC-004: how each listed transaction says it was allocated.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Each_item_says_how_it_was_allocated_and_how_sure_the_engine_was()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var manual = await SeedAsync(fixture, account, November, 1m, "Manual", categoryId: food.Id);
        var exact = await AutomaticAsync(account, food.Id, "Exact", AutomaticStage.Exact, 1m);
        var merchant = await AutomaticAsync(account, food.Id, "Merchant", AutomaticStage.Merchant, 1m);
        var family = await AutomaticAsync(account, food.Id, "Family", AutomaticStage.Merchant, 0.95m);
        var model = await AutomaticAsync(account, food.Id, "Model", AutomaticStage.Ml, 0.9345m);
        var nearly = await AutomaticAsync(account, food.Id, "Nearly", AutomaticStage.Ml, 0.9960m);
        var unscored = await AutomaticAsync(account, food.Id, "Unscored", AutomaticStage.Ml, null);
        var loose = await SeedAsync(fixture, account, November, 2m, "Loose");

        var items = (await TransactionsAsync(client, "2026-11", food.Id.ToString()))
            .Concat(await TransactionsAsync(client, "2026-11", "unallocated"))
            .ToDictionary(item => item.Id, item => (item.Allocation, item.ConfidencePercent));

        Assert.Equal(("Manual", null), items[manual]);
        Assert.Equal(("Automatic", 100), items[exact]);
        Assert.Equal(("Automatic", 100), items[merchant]);
        Assert.Equal(("Automatic", 95), items[family]);
        Assert.Equal(("Automatic", 93), items[model]);
        Assert.Equal(("Automatic", 99), items[nearly]);
        Assert.Equal(("Automatic", null), items[unscored]);
        Assert.Equal((null, null), items[loose]);

        using var other = await SignedInClientAsync(fixture.Factory);
        Assert.Empty(await TransactionsAsync(other, "2026-11", "unallocated"));
    }

    private async Task<Guid> AutomaticAsync(
        Guid account, Guid category, string description, AutomaticStage stage, decimal? confidence)
    {
        var id = await SeedAsync(fixture, account, November, 1m, description);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Guid? node = category;
        AllocationSource? source = AllocationSource.Automatic;
        AutomaticStage? by = stage;
        await db.Transactions.Where(row => row.Id == id).ExecuteUpdateAsync(setters => setters
            .SetProperty(row => row.CategoryNodeId, node)
            .SetProperty(row => row.AllocationSource, source)
            .SetProperty(row => row.AutomaticStage, by)
            .SetProperty(row => row.AutomaticConfidence, confidence));
        return id;
    }

    // 077 spec scenarios 1, 2, 4, 5 and SC-001.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_description_note_shows_on_exactly_that_description_until_cleared()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Everyday");
        var first = await SeedAsync(fixture, account, November, 1m, "SHRI DURGA ENTERPR ALTONA NORTH");
        var same = await SeedAsync(fixture, account, November, 2m, "shri durga  enterpr altona north");
        var elsewhere = await SeedAsync(fixture, account, November, 3m, "SHRI DURGA ENTERPR LAVERTON");

        var note = await AddNoteAsync(client, first, "Description", "End of week treats");

        await AssertNotesAsync(client, (first, ["End of week treats"]), (same, ["End of week treats"]), (elsewhere, []));

        using var edit = await PutNoteAsync(client, note.Id, "Treats", note.Version);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        await AssertNotesAsync(client, (first, ["Treats"]), (same, ["Treats"]), (elsewhere, []));

        using var clear = await PutNoteAsync(client, note.Id, "  ", note.Version + 1);
        Assert.Equal(HttpStatusCode.NoContent, clear.StatusCode);
        await AssertNotesAsync(client, (first, []), (same, []), (elsewhere, []));
    }

    // Spec scenarios 3 and 7, FR-004 and FR-005.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_merchant_note_shows_on_its_merchant_only_after_the_description_note()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Everyday");
        var hoppers = await SeedAsync(fixture, account, November, 1m, "BUNNINGS HOPPERS CROSSING");
        var altona = await SeedAsync(fixture, account, November, 2m, "BUNNINGS ALTONA");
        var family = await SeedAsync(fixture, account, November, 3m, "BUNNINGS GATE");
        await SetKeysAsync(fixture, family, "BUNNINGS GATE", "BUNNINGS GATE");

        await AddNoteAsync(client, hoppers, "Merchant", "Hardware");
        await AddNoteAsync(client, altona, "Description", "Near the station");

        var items = (await TransactionsAsync(client, "2026-11", "unallocated")).ToDictionary(item => item.Id);
        Assert.Equal([("Merchant", "Hardware")], items[hoppers].Notes!.Select(note => (note.Coverage, note.Text)));
        Assert.Equal(
            [("Description", "Near the station"), ("Merchant", "Hardware")],
            items[altona].Notes!.Select(note => (note.Coverage, note.Text)));
        Assert.Empty(items[family].Notes!);
        Assert.Equal(["Description", "Merchant"], items[altona].NoteCoverages!);
    }

    // Spec scenarios 6, 8 and 9.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Coverages_and_notes_follow_each_transactions_keys()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Everyday");
        var smith = await SeedAsync(fixture, account, November, 1m, "TRANSFER TO JOHN SMITH");
        var citizen = await SeedAsync(fixture, account, November, 2m, "TRANSFER TO JOHN CITIZEN");
        var noMerchant = await SeedAsync(fixture, account, November, 3m, "12345");
        var blank = await SeedAsync(fixture, account, November, 4m, "Blank one");
        var otherBlank = await SeedAsync(fixture, account, November, 5m, "Blank two");
        var unkeyed = await SeedAsync(fixture, account, November, 6m, "Not keyed yet");
        await SetKeysAsync(fixture, blank, string.Empty, null);
        await SetKeysAsync(fixture, otherBlank, string.Empty, null);
        await SetKeysAsync(fixture, unkeyed, null, null);

        await AddNoteAsync(client, smith, "Merchant", "Smith");
        await AddNoteAsync(client, citizen, "Merchant", "Citizen");
        await AddNoteAsync(client, blank, "Transaction", "Only this one");

        var items = (await TransactionsAsync(client, "2026-11", "unallocated")).ToDictionary(item => item.Id);
        await AssertNotesAsync(client, (smith, ["Smith"]), (citizen, ["Citizen"]), (noMerchant, []),
            (blank, ["Only this one"]), (otherBlank, []), (unkeyed, []));
        Assert.Equal(["Description"], items[noMerchant].NoteCoverages!);
        Assert.Equal(["Transaction"], items[blank].NoteCoverages!);
        Assert.Empty(items[unkeyed].NoteCoverages!);
    }

    // FR-009 and FR-011.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_note_never_shows_and_a_note_changes_no_allocation()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(owner, "Food");
        var mine = await SeedAsync(
            fixture, await CreateAccountAsync(owner, "Everyday"), November, 1m, "BUNNINGS ALTONA", categoryId: food.Id);
        var theirs = await SeedAsync(
            fixture, await CreateAccountAsync(other, "Everyday"), November, 1m, "BUNNINGS ALTONA");
        var before = Assert.Single(await TransactionsAsync(owner, "2026-11", food.Id.ToString()));

        await AddNoteAsync(owner, mine, "Merchant", "Mine");

        var listed = Assert.Single(await TransactionsAsync(other, "2026-11", "unallocated"));
        Assert.Equal(theirs, listed.Id);
        Assert.Empty(listed.Notes!);
        var after = Assert.Single(await TransactionsAsync(owner, "2026-11", food.Id.ToString()));
        Assert.Equal((before.CategoryId, before.Allocation), (after.CategoryId, after.Allocation));
        Assert.Equal(food.Id, await AllocationOfAsync(fixture, mine));
    }

    // A month's distinct keys and ids together pass SQL Server's 2,100 parameter limit (DOT-002).
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_very_large_month_still_lists_with_its_notes()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await CreateAccountAsync(client, "Everyday");
        var first = await SeedAsync(fixture, account, November, 1m, "BUNNINGS ALTONA");
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            for (var index = 0; index < 2_200; index++)
            {
                // Letters only, so each row has its own description and merchant keys.
                var name = new string([.. $"{index:D4}".Select(digit => (char)('A' + digit - '0'))]);
                Assert.True(Transaction.TryCreate(
                    account, November, $"SHOP{name} TOWN", 1m, TransactionDirection.Outgoing, null,
                    index + 2, DateTimeOffset.UtcNow, out var transaction));
                db.Transactions.Add(transaction!);
            }

            await db.SaveChangesAsync();
        }

        await AddNoteAsync(client, first, "Merchant", "Hardware");

        var items = await TransactionsAsync(client, "2026-11", "unallocated");

        Assert.Equal(2_201, items.Count);
        Assert.Equal("Hardware", Assert.Single(items.Single(item => item.Id == first).Notes!).Text);
    }

    private static async Task AssertNotesAsync(HttpClient client, params (Guid Id, string[] Texts)[] expected)
    {
        var items = (await TransactionsAsync(client, "2026-11", "unallocated")).ToDictionary(item => item.Id);
        foreach (var (id, texts) in expected)
        {
            Assert.Equal(texts, items[id].Notes!.Select(note => note.Text));
        }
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

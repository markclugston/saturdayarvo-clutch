using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Imports.ImportOrderTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class WorkRecordingTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_bulk_allocation_records_work_per_key_and_counts_one_action()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var food = await user.CategoryAsync("Food");
        var first = await user.SeedRowAsync("Woolworths Altona");
        var second = await user.SeedRowAsync("woolworths  altona");
        var third = await user.SeedRowAsync("Coles Newport");
        var before = DateTimeOffset.UtcNow;

        await user.AllocateRowsAsync(food, first, second, third);

        var items = await user.WorkItemsAsync();
        Assert.Equal(["COLES NEWPORT", "WOOLWORTHS ALTONA"], items.Select(item => item.DescriptionKey).Order());
        Assert.All(items, item => Assert.Equal(CategorisationWorkKind.Keys, item.Kind));
        var state = await user.StateAsync();
        Assert.Equal((1, 1), (state.SignalsRevision, state.ManualActionsRevision));
        Assert.True(state.LastSignalChangeAtUtc >= before);
        var row = await user.RowAsync(first);
        Assert.Equal(AllocationSource.Manual, row.AllocationSource);
        Assert.True(row.AllocationDecidedAtUtc >= before);
        Assert.Equal(1, row.AllocationVersion);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_allocation_that_changes_nothing_records_nothing()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var row = await user.SeedRowAsync("Woolworths Altona");

        await user.AllocateRowsAsync(null, row);

        Assert.Empty(await user.WorkItemsAsync());
    }

    // 078 FR-006: a change to a decision reaches the other spellings of the merchant.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_changed_decision_re_evaluates_the_cut_spellings()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var grooming = await user.CategoryAsync("Grooming");
        var gifts = await user.CategoryAsync("Gifts");
        var shorter = await user.SeedRowAsync("SHRI DURGA ENTERPR ALTONA NORTH AUS");
        var longer = await user.SeedRowAsync("SHRI DURGA ENTERPRIS ONA NORTH VIC AU");
        await user.AllocateRowsAsync(grooming, shorter);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(longer, grooming, AutomaticStage.Merchant);

        await user.AllocateRowsAsync(gifts, shorter);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(longer, gifts, AutomaticStage.Merchant);
    }

    // 078 FR-005, FR-006: a new name can make a cut ambiguous, and its removal joins the two again.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_name_that_makes_a_cut_ambiguous_withdraws_the_match_until_it_is_removed()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var printing = await user.CategoryAsync("Printing");
        var chosen = await user.SeedRowAsync("ACME PRINT");
        var printers = await user.SeedRowAsync("ACME PRINTERS");
        await user.AllocateRowsAsync(printing, chosen);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(printers, printing, AutomaticStage.Merchant);
        var savings = await CreateAccountAsync(user.Client, "Savings");

        await ImportAsync(user.Client, savings, Csv(("2026-02-01", "ACME PRINTING", "-10", "90")));
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(printers);

        using var response = await SendAsync(user.Client, HttpMethod.Delete, $"/api/accounts/{savings}", null);
        response.EnsureSuccessStatusCode();
        await user.DrainAsync();

        await user.AssertAutomaticAsync(printers, printing, AutomaticStage.Merchant);
    }
}

using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;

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
}

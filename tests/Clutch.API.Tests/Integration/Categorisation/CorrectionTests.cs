using System.Net;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class CorrectionTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_correction_withdraws_the_other_rows_and_is_audited_as_one()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var health = await user.CategoryAsync("Health");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var corrected = await user.SeedRowAsync("Snap Fitness");
        var other = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        await user.AllocateRowsAsync(health, corrected);
        await user.DrainAsync();

        var row = await user.RowAsync(corrected);
        Assert.Equal((health, AllocationSource.Manual), (row.CategoryNodeId!.Value, row.AllocationSource!.Value));
        await user.AssertUnallocatedAsync(other);
        Assert.EndsWith(
            "was moved from Gym to Health, correcting exact matching.",
            Assert.Single(await user.AuditsAsync("TransactionAllocateCorrection")));
        Assert.Single(await user.AuditsAsync("TransactionAllocate"));
    }

    // US3 scenario 3, FR-042: once Unallocated, the decision teaches nothing, as if never made.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Setting_the_only_decision_to_unallocated_withdraws_what_relied_on_it()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var automatic = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(automatic, gym, AutomaticStage.Exact);
        var before = await user.StateAsync();

        await user.AllocateRowsAsync(null, chosen);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(chosen, automatic);
        var after = await user.StateAsync();
        Assert.Equal(before.SignalsRevision + 1, after.SignalsRevision);
        Assert.Equal(before.ManualActionsRevision + 1, after.ManualActionsRevision);
    }

    // US3 scenario 4, FR-045: an unallocated row is judged like one never categorised, so the
    // evidence still standing may give it back the category the user removed.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_row_set_to_unallocated_may_be_categorised_again_by_the_evidence_left()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var kept = await user.SeedRowAsync("Snap Fitness");
        var removed = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, kept, removed);
        await user.DrainAsync();

        await user.AllocateRowsAsync(null, removed);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(removed, gym, AutomaticStage.Exact);
        var row = await user.RowAsync(kept);
        Assert.Equal((gym, AllocationSource.Manual), (row.CategoryNodeId!.Value, row.AllocationSource!.Value));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Confirming_an_automatic_category_makes_it_manual_without_a_correction()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var confirmed = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        await user.AllocateRowsAsync(gym, confirmed);

        Assert.Equal(AllocationSource.Manual, (await user.RowAsync(confirmed)).AllocationSource);
        Assert.Empty(await user.AuditsAsync("TransactionAllocateCorrection"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_deleted_category_is_withdrawn_from_manual_and_automatic_rows()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var parent = await user.CategoryAsync("Health");
        var gym = await user.CategoryAsync("Gym", parent);
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var automatic = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        using var response = await SendAsync(user.Client, HttpMethod.Delete, $"/api/category-nodes/{parent}", null);
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}");
        await user.SettleAsync();

        await user.AssertUnallocatedAsync(chosen, automatic);
        Assert.Empty(await user.WorkItemsAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_category_deleted_while_a_batch_assigns_into_it_leaves_the_row_unallocated()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var waiting = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        Task<HttpResponseMessage>? delete = null;
        user.Runner.BeforeBatchCommit = async _ =>
        {
            if (delete is null)
            {
                delete = Task.Run(() => SendAsync(user.Client, HttpMethod.Delete, $"/api/category-nodes/{gym}", null));
                await Task.WhenAny(delete, Task.Delay(TimeSpan.FromSeconds(1)));
            }
        };
        try
        {
            await user.RunAsync();
            using var response = await delete!;
            Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}");
        }
        finally
        {
            user.Runner.BeforeBatchCommit = null;
        }

        await user.SettleAsync();
        await user.AssertUnallocatedAsync(chosen, waiting);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_the_only_decision_withdraws_what_relied_on_it()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var automatic = await user.SeedRowAsync("Snap Fitness");
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();
        var before = await user.StateAsync();

        using var response = await SendAsync(
            user.Client, HttpMethod.Delete, $"/api/accounts/{user.AccountId}/transactions/{chosen}", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(automatic);
        var after = await user.StateAsync();
        Assert.Equal(before.SignalsRevision + 1, after.SignalsRevision);
        Assert.Equal(before.ManualActionsRevision, after.ManualActionsRevision);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_an_account_removes_its_decisions()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var second = await CreateAccountAsync(user.Client, "Savings");
        var automatic = await user.SeedRowAsync("Snap Fitness", accountId: second);
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(automatic, gym, AutomaticStage.Exact);

        using var response = await SendAsync(user.Client, HttpMethod.Delete, $"/api/accounts/{user.AccountId}", null);
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}");
        Assert.Contains(await user.WorkItemsAsync(), item => item.Kind == CategorisationWorkKind.All);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(automatic);
    }
}

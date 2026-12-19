using System.Diagnostics;
using System.Diagnostics.Metrics;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Imports.ImportOrderTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class ExactMatchingTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_allocation_categorises_identical_descriptions_of_the_same_direction_and_owner()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var other = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var chosen = new List<Guid>();
        for (var index = 0; index < 4; index++)
        {
            chosen.Add(await user.SeedRowAsync("Snap Fitness"));
        }

        var same = await user.SeedRowAsync("SNAP   FITNESS");
        var different = await user.SeedRowAsync("Netflix.com");
        var refund = await user.SeedRowAsync("Snap Fitness", direction: TransactionDirection.Incoming);
        // A different decision on a transaction more than 13 months old is set aside (FR-006).
        var manual = await user.SeedRowAsync(
            "Snap Fitness", fun, date: DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-20));
        var foreign = await other.SeedRowAsync("Snap Fitness");

        await user.AllocateRowsAsync(gym, [.. chosen]);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(same, gym, AutomaticStage.Exact);
        await user.AssertUnallocatedAsync(different, refund);
        await other.AssertUnallocatedAsync(foreign);
        Assert.Equal(fun, (await user.RowAsync(manual)).CategoryNodeId);
        Assert.Empty(await user.WorkItemsAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_budget_review_totals_include_automatic_categorisations()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var date = new DateOnly(2026, 11, 3);
        var chosen = await user.SeedRowAsync("Snap Fitness", date: date);
        await user.SeedRowAsync("Snap Fitness", amount: 15m, date: date);

        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        var summary = await SummaryAsync(user.Client, "2026-11");
        var category = Assert.Single(summary.Categories);
        Assert.Equal(("25.00", 2), (category.Total, category.Count));
        Assert.Equal(0, summary.Unallocated.Count);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_payment_with_no_merchant_is_categorised_by_one_decision()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var bills = await user.CategoryAsync("Bills");
        var rows = new List<Guid>();
        for (var index = 0; index < 3; index++)
        {
            rows.Add(await user.SeedRowAsync("Direct Debit"));
        }

        await user.AllocateRowsAsync(bills, rows[0]);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(rows[1], bills, AutomaticStage.Exact);
        await user.AssertAutomaticAsync(rows[2], bills, AutomaticStage.Exact);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task More_than_one_batch_of_matches_appears_within_two_seconds()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        await user.QueryAsync(async db =>
        {
            for (var index = 0; index < 1_000; index++)
            {
                // Several on a date, so a batch ends part way through one.
                Assert.True(Transaction.TryCreate(
                    user.AccountId, new DateOnly(2025, 1, 1).AddDays(index / 7), "Snap Fitness", 10m,
                    TransactionDirection.Outgoing, null, index % 7 + 1, DateTimeOffset.UtcNow, out var row));
                db.Transactions.Add(row!);
            }

            return await db.SaveChangesAsync();
        });
        await user.AllocateRowsAsync(gym, chosen);

        var elapsed = Stopwatch.StartNew();
        var result = await user.RunAsync();
        elapsed.Stop();

        Assert.Equal("succeeded", result!.Outcome);
        Assert.Equal(1_000, await user.QueryAsync(db => db.Transactions.CountAsync(row =>
            row.AccountId == user.AccountId && row.AllocationSource == AllocationSource.Automatic)));
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(2), $"Took {elapsed.Elapsed}.");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Each_automatic_change_writes_one_audit_record()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        await user.SeedRowAsync("Snap Fitness", amount: 30m);
        await user.SeedRowAsync("Snap Fitness", amount: 30m);

        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();
        // A repeated run changes nothing and records nothing.
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        var audits = await user.AuditsAsync("TransactionAutoCategorise");
        Assert.Equal(2, audits.Count);
        Assert.All(audits, text =>
        {
            Assert.StartsWith("Transaction Snap Fitness (", text);
            Assert.EndsWith(
                "was categorised automatically from Unallocated to Gym by exact matching: "
                + "all 1 decisions for this description name this category. Confidence 100%.",
                text);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_set_aside_signal_is_named_in_the_audit_entry()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        await user.SeedRowAsync("Snap Fitness", fun, date: DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-20));
        var chosen = await user.SeedRowAsync("Snap Fitness");
        var target = await user.SeedRowAsync("Snap Fitness", amount: 30m);

        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(target, gym, AutomaticStage.Exact);
        Assert.Contains(await user.AuditsAsync("TransactionAutoCategorise"), text => text.EndsWith(
            "by exact matching: all 1 decisions for this description name this category; "
            + "1 older than 13 months set aside. Confidence 100%.",
            StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_new_conflicting_decision_returns_the_automatic_rows_to_unallocated_and_keeps_manual_ones()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var first = await user.SeedRowAsync("Snap Fitness");
        var automatic = await user.SeedRowAsync("Snap Fitness", amount: 30m);
        var second = await user.SeedRowAsync("Snap Fitness", amount: 40m);
        await user.AllocateRowsAsync(gym, first);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(automatic, gym, AutomaticStage.Exact);

        await user.AllocateRowsAsync(fun, second);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(automatic);
        Assert.Equal(gym, (await user.RowAsync(first)).CategoryNodeId);
        Assert.Equal(fun, (await user.RowAsync(second)).CategoryNodeId);
        Assert.Null((await user.RowAsync(automatic)).AutomaticConfidence);
        var audits = await user.AuditsAsync("TransactionAutoCategorise");
        Assert.Contains(audits, text => text.EndsWith(
            "from Gym to Unallocated by re-evaluation: not certain.", StringComparison.Ordinal));
    }
}

[Collection(SqlServerCollection.Name)]
public sealed class UncertainKeyTests(SqlServerFixture fixture)
{
    // US1 scenario 13: reallocating the one dissenting decision makes the key certain again.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Reallocating_the_one_other_decision_makes_the_key_certain_again()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var entertainment = await user.CategoryAsync("Entertainment");
        var subscriptions = await user.CategoryAsync("Subscriptions");
        var first = await user.SeedRowAsync("SPOTIFY P1234");
        var other = await user.SeedRowAsync("SPOTIFY P1234");
        var target = await user.SeedRowAsync("SPOTIFY P1234");
        await user.AllocateRowsAsync(entertainment, first);
        await user.AllocateRowsAsync(subscriptions, other);
        await user.DrainAsync();
        await user.AssertUnallocatedAsync(target);

        await user.AllocateRowsAsync(entertainment, other);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(target, entertainment, AutomaticStage.Exact);
    }

    // FR-003: a withdrawn step 1 allocation is left for the next stage 3 run.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_key_that_stops_being_certain_leaves_its_rows_for_step_3()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var history = await MlHistory.SeedAsync(user);
        await history.TriggerAsync(user);
        await user.SettleAsync();
        var first = await user.SeedRowAsync("Snap Studio");
        var automatic = await user.SeedRowAsync("Snap Studio");
        var second = await user.SeedRowAsync("Snap Studio");
        await user.AllocateRowsAsync(history.Gym, first);
        await user.RunAsync();
        await user.AssertAutomaticAsync(automatic, history.Gym, AutomaticStage.Exact);

        await user.AllocateRowsAsync(history.Fuel, second);
        await user.RunAsync();

        await user.AssertUnallocatedAsync(automatic);
        Assert.True((await user.StateAsync()).ScoringPending);
    }

    // 075 contracts/metrics.md: with no model, an uncertain transaction ends Unallocated here.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_uncertain_transaction_with_no_model_is_counted_as_an_abstention()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var fun = await user.CategoryAsync("Fun");
        var first = await user.SeedRowAsync("Snap Studio");
        var second = await user.SeedRowAsync("Snap Studio", fun);
        await user.SeedRowAsync("Snap Studio");
        var reasons = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meter) =>
        {
            if (instrument.Name == "clutch.categorisation.abstentions")
            {
                meter.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            reasons.AddRange(tags.ToArray().Select(tag => $"{tag.Value}")));
        listener.Start();

        await user.AllocateRowsAsync(gym, first);
        await user.DrainAsync();

        Assert.Contains("not_certain_merchant", reasons);
    }
}

[Collection(SqlServerCollection.Name)]
public sealed class MerchantMatchingTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_decision_categorises_the_merchants_other_descriptions()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var groceries = await user.CategoryAsync("Groceries");
        var altona = await user.SeedRowAsync("Woolworths Altona");
        var newport = await user.SeedRowAsync("Woolworths Newport 1234");
        var online = await user.SeedRowAsync("Woolworths Online");

        await user.AllocateRowsAsync(groceries, altona);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(online, groceries, AutomaticStage.Merchant);
        await user.AssertAutomaticAsync(newport, groceries, AutomaticStage.Merchant);
        var audits = await user.AuditsAsync("TransactionAutoCategorise");
        Assert.Equal(2, audits.Count());
        Assert.All(audits, audit => Assert.Contains(
            "by merchant matching: all 1 decisions for merchant WOOLWORTHS name this category. Confidence 95%.", audit));
    }

    // 078 US1 scenarios 1 and 2, SC-001: the bank cut the name short, whichever spelling was decided.
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("SHRI DURGA ENTERPR ALTONA NORTH AUS", "SHRI DURGA ENTERPRIS ONA NORTH VIC AU")]
    [InlineData("SHRI DURGA ENTERPRIS ONA NORTH VIC AU", "SHRI DURGA ENTERPR ALTONA NORTH AUS")]
    public async Task One_decision_covers_a_cut_off_spelling_of_the_merchant(string decided, string other)
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var grooming = await user.CategoryAsync("Grooming");
        var chosen = await user.SeedRowAsync(decided);
        var cut = await user.SeedRowAsync(other);

        await user.AllocateRowsAsync(grooming, chosen);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(cut, grooming, AutomaticStage.Merchant);
        Assert.Equal(0.90m, (await user.RowAsync(cut)).AutomaticConfidence);
        Assert.Contains("Confidence 90%.", Assert.Single(await user.AuditsAsync("TransactionAutoCategorise")));
    }

    // 078 US1 scenario 3.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Spellings_that_disagree_leave_the_merchant_uncertain()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var grooming = await user.CategoryAsync("Grooming");
        var gifts = await user.CategoryAsync("Gifts");
        var shorter = await user.SeedRowAsync("SHRI DURGA ENTERPR ALTONA NORTH AUS");
        var longer = await user.SeedRowAsync("SHRI DURGA ENTERPRIS ONA NORTH VIC AU");
        var third = await user.SeedRowAsync("SHRI DURGA ENTERPR WERRIBEE AUS");

        await user.AllocateRowsAsync(grooming, shorter);
        await user.AllocateRowsAsync(gifts, longer);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(third);
    }

    // 078 US1 scenario 4 and FR-007: a different earlier word, or another user's decision, matches nothing.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_different_earlier_word_or_another_users_decision_is_not_matched()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var stranger = await EngineUser.CreateAsync(fixture);
        var dining = await user.CategoryAsync("Dining");
        var cafe = await user.SeedRowAsync("ACME CAFE NORTHERN");
        var bakery = await user.SeedRowAsync("ACME BAKERY NORTHERNS");
        var theirs = await stranger.SeedRowAsync("ACME CAFE NORTHERNS");

        await user.AllocateRowsAsync(dining, cafe);
        await user.DrainAsync();
        await stranger.DrainAsync();

        await user.AssertUnallocatedAsync(bakery);
        await stranger.AssertUnallocatedAsync(theirs);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_decision_categorises_a_description_differing_only_in_numbers()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var school = await user.CategoryAsync("School");
        var chosen = await user.SeedRowAsync("EMMANUEL COLLEGE 39939 - 146036", date: new DateOnly(2026, 11, 2));
        var earlier = await user.SeedRowAsync("EMMANUEL COLLEGE 39885 - 146036", date: new DateOnly(2026, 10, 2));

        await user.AllocateRowsAsync(school, chosen);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(earlier, school, AutomaticStage.Merchant);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_name_seen_by_itself_joins_the_longer_names_that_start_with_it()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var dining = await user.CategoryAsync("Dining");
        var altona = await user.SeedRowAsync("MCDONALDS ALTONA ALTONA GATE AUS");
        var laverton = await user.SeedRowAsync("MCDONALDS LAVERTON LAVERTON AUS");
        var kangaroo = await user.SeedRowAsync("MCDONALDS KANGAROO F GAROO FLATV");
        var warehouse = await user.SeedRowAsync("CHEMIST WAREHOUSE");
        var king = await user.SeedRowAsync("CHEMIST KING");

        await user.AllocateRowsAsync(dining, altona, warehouse);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(laverton, dining, AutomaticStage.Merchant);
        await user.AssertAutomaticAsync(kangaroo, dining, AutomaticStage.Merchant);
        await user.AssertUnallocatedAsync(king);
    }

    // FR-004, FR-024: a transaction that teaches nothing can still join names into a family.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_imported_name_seen_by_itself_joins_longer_names_in_other_accounts()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var dining = await user.CategoryAsync("Dining");
        var altona = await user.SeedRowAsync("MCDONALDS ALTONA ALTONA GATE AUS");
        var kangaroo = await user.SeedRowAsync("MCDONALDS KANGAROO F GAROO FLATV");
        await user.AllocateRowsAsync(dining, altona);
        await user.DrainAsync();
        await user.AssertUnallocatedAsync(kangaroo);
        var savings = await CreateAccountAsync(user.Client, "Savings");

        await ImportAsync(user.Client, savings, Csv(("2026-02-01", "MCDONALDS LAVERTON LAVERTON AUS", "-10", "90")));
        await user.DrainAsync();

        await user.AssertAutomaticAsync(kangaroo, dining, AutomaticStage.Merchant);
    }

    // Two deletes at once would each still see the other's row, so a removal never relies on that.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Removing_one_of_two_plain_names_still_records_work_for_the_family()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var first = await user.SeedRowAsync("MCDONALDS LAVERTON LAVERTON AUS");
        await user.SeedRowAsync("MCDONALDS LAVERTON LAVERTON AUS");
        await user.SeedRowAsync("MCDONALDS KANGAROO F GAROO FLATV");
        await user.AllocateRowsAsync(await user.CategoryAsync("Dining"), await user.SeedRowAsync("Netflix.com"));
        await user.DrainAsync();

        using var response = await SendAsync(
            user.Client, HttpMethod.Delete, $"/api/accounts/{user.AccountId}/transactions/{first}", null);
        response.EnsureSuccessStatusCode();

        Assert.Equal(2, (await user.WorkItemsAsync()).Count(item => item.MerchantKey == "MCDONALDS"));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Removing_the_only_plain_name_withdraws_what_relied_on_the_family(bool deleteAccount)
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var dining = await user.CategoryAsync("Dining");
        var savings = await CreateAccountAsync(user.Client, "Savings");
        var altona = await user.SeedRowAsync("MCDONALDS ALTONA ALTONA GATE AUS");
        var kangaroo = await user.SeedRowAsync("MCDONALDS KANGAROO F GAROO FLATV");
        var plain = await user.SeedRowAsync("MCDONALDS LAVERTON LAVERTON AUS", accountId: savings);
        await user.AllocateRowsAsync(dining, altona);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(kangaroo, dining, AutomaticStage.Merchant);

        var path = deleteAccount ? $"/api/accounts/{savings}" : $"/api/accounts/{savings}/transactions/{plain}";
        using var response = await SendAsync(user.Client, HttpMethod.Delete, path, null);
        response.EnsureSuccessStatusCode();
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(kangaroo);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_longer_name_with_its_own_decision_keeps_it_and_a_split_family_is_left()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var groceries = await user.CategoryAsync("Groceries");
        var fuel = await user.CategoryAsync("Fuel");
        var plain = await user.SeedRowAsync("COLES");
        var shop = await user.SeedRowAsync("COLES 0663");
        var express = await user.SeedRowAsync("COLES EXPRESS 123");
        var otherExpress = await user.SeedRowAsync("COLES EXPRESS NEWPORT CAR WASH");
        var online = await user.SeedRowAsync("COLES ONLINE CENTRAL");

        await user.AllocateRowsAsync(groceries, plain);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(online, groceries, AutomaticStage.Merchant);

        await user.AllocateRowsAsync(fuel, express);
        await user.DrainAsync();

        await user.AssertAutomaticAsync(otherExpress, fuel, AutomaticStage.Merchant);
        await user.AssertAutomaticAsync(shop, groceries, AutomaticStage.Merchant);
        // The family now disagrees, so a name with no decision of its own is left.
        await user.AssertUnallocatedAsync(online);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_merchant_that_goes_either_way_is_left_and_its_merchant_rows_are_withdrawn()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var garden = await user.CategoryAsync("Garden");
        var tools = await user.CategoryAsync("Tools");
        var first = await user.SeedRowAsync("Bunnings Altona");
        var second = await user.SeedRowAsync("Bunnings Newport");
        var third = await user.SeedRowAsync("Bunnings Werribee");
        var fourth = await user.SeedRowAsync("Bunnings Laverton");
        await user.AllocateRowsAsync(garden, first, second);
        await user.DrainAsync();
        await user.AssertAutomaticAsync(third, garden, AutomaticStage.Merchant);

        await user.AllocateRowsAsync(tools, fourth);
        await user.DrainAsync();

        await user.AssertUnallocatedAsync(third);
        Assert.Contains("from Garden to Unallocated by re-evaluation: not certain.",
            (await user.AuditsAsync("TransactionAutoCategorise"))[^1]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_rule_version_change_recomputes_keys_and_evaluates_again()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var groceries = await user.CategoryAsync("Groceries");
        var altona = await user.SeedRowAsync("Coles Altona");
        var newport = await user.SeedRowAsync("Coles Newport");
        var online = await user.SeedRowAsync("Coles Online");
        await user.AllocateRowsAsync(groceries, altona, newport);
        await user.DrainAsync();
        // As an older rule set would have left it: another key, and no merchant evidence.
        await user.QueryAsync(db => db.Transactions
            .Where(row => row.Id == online)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.MerchantKey, "OLD KEY")
                .SetProperty(row => row.CategoryNodeId, (Guid?)null)
                .SetProperty(row => row.AllocationSource, (AllocationSource?)null)
                .SetProperty(row => row.AutomaticStage, (AutomaticStage?)null)
                .SetProperty(row => row.AutomaticConfidence, (decimal?)null)
                .SetProperty(row => row.MerchantRulesVersion, -1)));

        await user.Factory.Services.GetRequiredService<CategorisationBackfill>()
            .RunAsync(CancellationToken.None);

        Assert.Contains(await user.WorkItemsAsync(), item => item.Kind == CategorisationWorkKind.All);
        Assert.Equal("COLES", (await user.RowAsync(online)).MerchantKey);
        await user.SettleAsync();
        await user.AssertAutomaticAsync(online, groceries, AutomaticStage.Merchant);
    }
}

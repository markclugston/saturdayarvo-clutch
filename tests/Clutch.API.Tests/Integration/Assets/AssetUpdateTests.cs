using System.Net;
using System.Net.Http.Json;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Accounts;
using Clutch.API.Application.Assets;
using Clutch.API.Domain.Assets;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;

namespace Clutch.API.Tests.Integration.Assets;

[Collection(SqlServerCollection.Name)]
public sealed class AssetUpdateTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Save_stores_the_name_added_and_removed_valuations_together_and_audits_them()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Old name", "Old words", valuations:
        [
            Valuation(100m, "2024-01-01"),
            Valuation(200m, "2025-01-01"),
        ]));
        var kept = created.Valuations.Single(item => item.ValuationDate == "2025-01-01");
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, Body(
            "New name",
            valuations:
            [
                Valuation(kept),
                Valuation(150m, "2024-01-01"),
                Valuation(300m, "2026-01-01"),
            ],
            editId: lease.EditId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<DetailDto>())!;
        Assert.Equal("New name", saved.Name);
        Assert.Null(saved.Description);
        Assert.Equal(
            ["2026-01-01", "2025-01-01", "2024-01-01"],
            saved.Valuations.Select(item => item.ValuationDate));
        Assert.Equal(kept.Id, saved.Valuations[1].Id);
        Assert.Equal(150m, saved.Valuations[2].Value);
        Assert.Equal(new LatestDto(300m, "2026-01-01"), (await ListAsync(client)).Assets[0].LatestValuation);
        Assert.Equal(AssetEditState.Saved, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Null(await ActiveEditIdAsync(fixture, created.Id));

        var audit = Assert.Single(await AuditsAsync(fixture, created.Id), row => row.EventCode == "AssetUpdate");
        Assert.Contains("Name changed from Old name to New name.", audit.Description, StringComparison.Ordinal);
        Assert.Contains("Description changed from Old words to (none).", audit.Description, StringComparison.Ordinal);
        Assert.Contains("300.00 AUD on 2026-01-01", audit.Description, StringComparison.Ordinal);
        Assert.Contains("Valuations removed: 100.00 AUD on 2024-01-01.", audit.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("200.00", audit.Description, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_id_that_is_not_a_stored_asset_cannot_be_saved()
    {
        using var client = await SignedInClientAsync(fixture.Factory);

        using var response = await SaveAsync(client, Guid.NewGuid(), Body("Anything", editId: Guid.NewGuid()));

        await AssertCodeAsync(response, HttpStatusCode.NotFound, "AssetNotFound");
        var list = await FullListAsync(client);
        Assert.True(Assert.Single(list.Assets).IsSystem);
    }

    [Theory]
    [InlineData("Savings", "This name is reserved for the system Savings asset")]
    [InlineData(" house ", "An asset with this name already exists")]
    [Trait("Category", "SqlServer")]
    public async Task A_save_with_a_reserved_or_used_name_is_refused_on_name(string name, string message)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAsync(client, Body("House"));
        var other = await CreateAsync(client, Body("Boat"));
        var lease = await LeaseAsync(client, other.Id);

        using var response = await SaveAsync(client, other.Id, Body(
            name, valuations: [Valuation(other.Valuations[0])], editId: lease.EditId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([message], (await ProblemAsync(response)).Errors!["name"]);
        Assert.Equal(["House", "Boat"], (await ListAsync(client)).Assets.Select(asset => asset.Name));
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
    }

    [Theory]
    [InlineData("Boat")]
    [InlineData("BOAT")]
    [Trait("Category", "SqlServer")]
    public async Task A_save_with_the_assets_own_name_is_accepted(string name)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Boat"));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, Body(
            name, valuations: [Valuation(created.Valuations[0])], editId: lease.EditId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("JPY")]
    [Trait("Category", "SqlServer")]
    public async Task A_saved_assets_currency_cannot_be_changed(string currencyCode)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Unchanged", valuations: [Valuation(5000m)]));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, Body(
            "Renamed",
            currencyCode: currencyCode,
            valuations: [Valuation(created.Valuations[0])],
            editId: lease.EditId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ["The currency cannot be changed"],
            (await ProblemAsync(response)).Errors!["currencyCode"]);
        var listed = Assert.Single((await ListAsync(client)).Assets);
        Assert.Equal("Unchanged", listed.Name);
        Assert.Equal("AUD", listed.CurrencyCode);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Equal(lease.EditId, await ActiveEditIdAsync(fixture, created.Id));
        Assert.Single(await AuditsAsync(fixture, created.Id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_description_longer_than_500_characters_is_audited_in_full()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body(description: new string('a', 500)));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, Body(
            description: new string('b', 500),
            valuations: [Valuation(created.Valuations[0])],
            editId: lease.EditId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var audit = Assert.Single(await AuditsAsync(fixture, created.Id), row => row.EventCode == "AssetUpdate");
        Assert.Contains(new string('a', 500), audit.Description, StringComparison.Ordinal);
        Assert.Contains(new string('b', 500), audit.Description, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Cash_flow_rules_are_stored_returned_in_order_and_audited()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var first = await Accounts(client, "Rent in");
        var second = await Accounts(client, "Parking in");
        var third = await Accounts(client, "Storage in");
        var loan = await Accounts(client, "Loan out");
        var costs = await Accounts(client, "Costs out");
        var created = await CreateAsync(client, Body("Flat"));
        Assert.Empty(created.IncomeAccounts);
        Assert.Empty(created.ExpenseAccounts);

        // The same description under two accounts.
        var saved = await SaveRulesAsync(
            client,
            created,
            [Income(first, "Rent", " Bond "), Income(second, "Rent", "Parking"), Income(third, "Z", "A")],
            [Expense(loan), Expense(costs)]);

        AssertIncome(saved, (first, ["Rent", "Bond"]), (second, ["Rent", "Parking"]), (third, ["Z", "A"]));
        var stored = await StoredAsync(client, created.Id);
        AssertIncome(stored, (first, ["Rent", "Bond"]), (second, ["Rent", "Parking"]), (third, ["Z", "A"]));
        Assert.Equal([loan, costs], stored.ExpenseAccounts.Select(entry => entry.AccountId));
        var audit = Assert.Single(await AuditsAsync(fixture, created.Id), row => row.EventCode == "AssetUpdate");
        Assert.Contains($"Income accounts changed from (none) to {first}, {second}, {third}.", audit.Description, StringComparison.Ordinal);
        Assert.Contains($"Expense accounts changed from (none) to {loan}, {costs}.", audit.Description, StringComparison.Ordinal);
        Assert.Contains($"Income descriptions added for account {first}: Rent; Bond.", audit.Description, StringComparison.Ordinal);
        Assert.Contains($"Income descriptions added for account {second}: Rent; Parking.", audit.Description, StringComparison.Ordinal);

        // Removing an entry, reordering, and a changed account that keeps its entry's descriptions.
        var changed = await SaveRulesAsync(
            client,
            saved,
            [Income(third, "A", "z"), Income(costs, "Rent", "Bond")],
            [Expense(first), Expense(second), Expense(loan)]);
        AssertIncome(await StoredAsync(client, created.Id), (third, ["A", "z"]), (costs, ["Rent", "Bond"]));
        Assert.Equal([first, second, loan], changed.ExpenseAccounts.Select(entry => entry.AccountId));
        Assert.Equal(
            2,
            await QueryAsync(fixture, db => db.Set<AssetIncomeAccount>().CountAsync(entry => entry.AssetId == created.Id)));

        await SaveRulesAsync(client, changed);
        var cleared = await StoredAsync(client, created.Id);
        Assert.Empty(cleared.IncomeAccounts);
        Assert.Empty(cleared.ExpenseAccounts);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Expense_accounts_keep_their_own_descriptions_in_order_and_are_audited()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var fuel = await Accounts(client, "Fuel out");
        var rates = await Accounts(client, "Rates out");
        var salary = await Accounts(client, "Salary in");
        var created = await CreateAsync(client, Body("Flat"));

        // The same text under two expense accounts, and under an income and an expense account.
        var saved = await SaveRulesAsync(
            client,
            created,
            [Income(salary, "Fuel")],
            [Expense(fuel, "Fuel", " Tolls "), Expense(rates, "Fuel", "Council")]);

        AssertExpense(saved, (fuel, ["Fuel", "Tolls"]), (rates, ["Fuel", "Council"]));
        AssertExpense(await StoredAsync(client, created.Id), (fuel, ["Fuel", "Tolls"]), (rates, ["Fuel", "Council"]));
        var lease = await LeaseAsync(client, created.Id);
        AssertExpense(lease.Asset, (fuel, ["Fuel", "Tolls"]), (rates, ["Fuel", "Council"]));
        var audit = Assert.Single(await AuditsAsync(fixture, created.Id), row => row.EventCode == "AssetUpdate");
        Assert.Contains($"Expense descriptions added for account {fuel}: Fuel; Tolls.", audit.Description, StringComparison.Ordinal);
        Assert.Contains($"Expense descriptions added for account {rates}: Fuel; Council.", audit.Description, StringComparison.Ordinal);

        // A removed description and a removed entry; the lease from above is still the active edit.
        using var response = await SaveAsync(
            client,
            created.Id,
            RulesBody(saved, lease.EditId, [Income(salary, "Fuel")], [Expense(fuel, "Fuel")]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertExpense(await StoredAsync(client, created.Id), (fuel, ["Fuel"]));
        Assert.Equal(
            1,
            await QueryAsync(fixture, db => db.Set<AssetExpenseAccount>().CountAsync(entry => entry.AssetId == created.Id)));
        var removal = (await AuditsAsync(fixture, created.Id)).Last(row => row.EventCode == "AssetUpdate");
        Assert.Contains($"Expense descriptions removed for account {fuel}: Tolls.", removal.Description, StringComparison.Ordinal);
        Assert.Contains($"Expense descriptions removed for account {rates}: Fuel; Council.", removal.Description, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_refused_expense_description_keeps_the_edit_active_and_the_stored_rules()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var account = await Accounts(client, "Fuel out");
        var created = await CreateAsync(client, Body("Flat"));
        var saved = await SaveRulesAsync(client, created, null, [Expense(account, "Fuel")]);
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(
            client, created.Id, RulesBody(saved, lease.EditId, null, [Expense(account, "Fuel", "FUEL")]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        using var release = await ReleaseAsync(client, created.Id, lease.EditId);
        AssertExpense(await StoredAsync(client, created.Id), (account, ["Fuel"]));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Five_accounts_in_each_list_with_five_descriptions_each_are_saved()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var ids = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            ids.Add(await Accounts(client, $"Account {index}"));
        }

        var descriptions = Enumerable.Range(0, 5).Select(index => $"{index}{new string('d', 99)}").ToArray();
        var expenseIds = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            expenseIds.Add(await Accounts(client, $"Expense {index}"));
        }

        var created = await CreateAsync(client, Body("Flat"));

        await SaveRulesAsync(
            client,
            created,
            ids.Select(id => Income(id, descriptions)).ToArray(),
            expenseIds.Select(id => Expense(id, descriptions)).ToArray());

        var stored = await StoredAsync(client, created.Id);
        Assert.Equal(ids, stored.IncomeAccounts.Select(entry => entry.AccountId));
        Assert.All(stored.IncomeAccounts, entry => Assert.Equal(descriptions, entry.Descriptions));
        Assert.Equal(expenseIds, stored.ExpenseAccounts.Select(entry => entry.AccountId));
        Assert.All(stored.ExpenseAccounts, entry => Assert.Equal(descriptions, entry.Descriptions));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_or_an_unknown_account_is_refused_on_its_entry(bool income, bool anothersAccount)
    {
        using var other = await SignedInClientAsync(fixture.Factory);
        var accountId = anothersAccount ? await Accounts(other, "Theirs") : Guid.NewGuid();
        using var client = await SignedInClientAsync(fixture.Factory);
        var mine = await Accounts(client, "Mine");
        var created = await CreateAsync(client, Body("Flat"));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, income
            ? RulesBody(created, lease.EditId, income: [Income(mine, "Rent"), Income(accountId, "Rent")])
            : RulesBody(created, lease.EditId, expense: [Expense(mine), Expense(accountId)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ProblemAsync(response)).Errors!;
        var field = $"{(income ? "income" : "expense")}Accounts[1].accountId";
        Assert.Equal([field], errors.Keys);
        Assert.Equal(["Choose one of your accounts"], errors[field]);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Single(await AuditsAsync(fixture, created.Id));
    }

    public static TheoryData<string, string, object?[], object?[]> InvalidRules
    {
        get
        {
            var account = Guid.NewGuid();
            object?[] six = Enumerable.Range(0, 6).Select(_ => (object?)Income(Guid.NewGuid())).ToArray();
            object?[] sixExpense = Enumerable.Range(0, 6).Select(_ => (object?)Expense(Guid.NewGuid())).ToArray();
            return new()
            {
                { "incomeAccounts", "Add up to 5 income accounts", six, [] },
                { "expenseAccounts", "Add up to 5 expense accounts", [], sixExpense },
                { "incomeAccounts[0].accountId", "Choose an account or remove this entry", [null], [] },
                { "expenseAccounts[0].accountId", "Choose an account or remove this entry", [], [Expense(null)] },
                { "incomeAccounts[1].accountId", "This account is already in the list", [Income(account), Income(account)], [] },
                { "expenseAccounts[1].accountId", "This account is already in the list", [], [Expense(account), Expense(account)] },
                { "incomeAccounts[0].descriptions", "Add up to 5 descriptions per account", [Income(account, "a", "b", "c", "d", "e", "f")], [] },
                { "incomeAccounts[0].descriptions", "Add at least one description", [Income(account)], [] },
                { "expenseAccounts[0].descriptions", "Add a description: this account is also an income account", [Income(account, "Rent")], [Expense(account)] },
                { "incomeAccounts[0].descriptions[0]", "Remove account and card numbers from the description", [Income(account, "Card 4111 1111 1111 1111")], [] },
                { "incomeAccounts[0].descriptions[1]", "This description is already in the list", [Income(account, "same", "SAME")], [] },
                { "expenseAccounts[0].descriptions", "Add up to 5 descriptions per account", [], [Expense(account, "a", "b", "c", "d", "e", "f")] },
                { "expenseAccounts[0].descriptions[0]", "Enter a description", [], [Expense(account, " ")] },
                { "expenseAccounts[0].descriptions[0]", "Enter a description of up to 100 characters", [], [Expense(account, new string('a', 101))] },
                { "expenseAccounts[0].descriptions[0]", "Remove account and card numbers from the description", [], [Expense(account, "Card 4111 1111 1111 1111")] },
                { "expenseAccounts[0].descriptions[1]", "This description is already in the list", [], [Expense(account, "same", "SAME")] },
            };
        }
    }

    [Theory]
    [MemberData(nameof(InvalidRules), DisableDiscoveryEnumeration = true)]
    [Trait("Category", "SqlServer")]
    public async Task Invalid_cash_flow_rules_are_refused_on_their_field(
        string field,
        string message,
        object?[] income,
        object?[] expense)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Flat"));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, RulesBody(created, lease.EditId, income, expense));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([message], (await ProblemAsync(response)).Errors![field]);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Single(await AuditsAsync(fixture, created.Id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_same_accounts_save_on_two_assets()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var rent = await Accounts(client, "Rent in");
        var bills = await Accounts(client, "Bills out");
        var first = await CreateAsync(client, Body("Flat"));
        var second = await CreateAsync(client, Body("Unit"));

        await SaveRulesAsync(client, first, [Income(rent, "Rent")], [Expense(bills)]);
        await SaveRulesAsync(client, second, [Income(rent, "Rent")], [Expense(bills)]);

        AssertIncome(await StoredAsync(client, first.Id), (rent, ["Rent"]));
        AssertIncome(await StoredAsync(client, second.Id), (rent, ["Rent"]));
    }

    // 058 FR-013: one account may be income and expense on one asset when the expense entry has a description.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_account_on_both_sides_saves_when_its_expense_entry_has_a_description()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var shared = await Accounts(client, "Rent and rates");
        var created = await CreateAsync(client, Body("Flat"));

        var saved = await SaveRulesAsync(client, created, [Income(shared, "Rent")], [Expense(shared, "Rates")]);

        AssertIncome(saved, (shared, ["Rent"]));
        AssertExpense(saved, (shared, ["Rates"]));
        var stored = await StoredAsync(client, created.Id);
        AssertIncome(stored, (shared, ["Rent"]));
        AssertExpense(stored, (shared, ["Rates"]));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_account_deleted_after_the_ownership_check_is_refused_on_each_entry_it_filled()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var keptId = await Accounts(client, "Staying");
        var accountId = await Accounts(client, "Going");
        var expenseId = await Accounts(client, "Going too");
        var created = await CreateAsync(client, Body("Flat"));
        var lease = await LeaseAsync(client, created.Id);
        var owner = await QueryAsync(fixture, db => db.Assets
            .Where(asset => asset.Id == created.Id)
            .Select(asset => asset.OwnerUserId)
            .SingleAsync());
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(fixture.ConnectionString)
            .AddInterceptors(new DeleteBeforeSave(fixture.ConnectionString, accountId, expenseId))
            .Options);
        var service = new AssetService(
            db,
            new AccountService(db, TimeProvider.System, NullLogger<AccountService>.Instance),
            TimeProvider.System,
            NullLogger<AssetService>.Instance);
        var valuation = created.Valuations[0];

        var exception = await Assert.ThrowsAsync<ApiProblemException>(() => service.SaveAsync(
            owner,
            created.Id,
            lease.EditId,
            new AssetCandidate(
                "Flat",
                null,
                "AUD",
                [new ValuationCandidate(valuation.Id.ToString(), valuation.Value, valuation.ValuationDate)],
                new CashFlowRulesCandidate(
                    [new IncomeAccountCandidate(keptId.ToString(), ["Rent"]), new IncomeAccountCandidate(accountId.ToString(), ["Rent"])],
                    [new ExpenseAccountCandidate(expenseId.ToString(), [])])),
            CancellationToken.None));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal(
            ["expenseAccounts[0].accountId", "incomeAccounts[1].accountId"],
            exception.Errors!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_database_refuses_two_descriptions_with_one_key_or_one_account_twice_in_a_list()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Accounts(client, "Rent in");
        var created = await CreateAsync(client, Body("Flat"));

        var descriptions = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(fixture, async db =>
        {
            db.Add(new AssetIncomeAccount(created.Id, accountId, 0, ["Rent", "RENT"]));
            return await db.SaveChangesAsync();
        }));
        var accounts = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(fixture, async db =>
        {
            db.Add(new AssetExpenseAccount(created.Id, accountId, 0, []));
            db.Add(new AssetExpenseAccount(created.Id, accountId, 1, []));
            return await db.SaveChangesAsync();
        }));

        Assert.Contains(
            "IX_AssetIncomeAccountDescriptions_AssetIncomeAccountId_DescriptionKey",
            descriptions.InnerException!.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "IX_AssetExpenseAccounts_AssetId_AccountId",
            accounts.InnerException!.Message,
            StringComparison.Ordinal);
    }

    private static void AssertExpense(DetailDto asset, params (Guid AccountId, string[] Descriptions)[] expected)
    {
        Assert.Equal(expected.Select(entry => entry.AccountId), asset.ExpenseAccounts.Select(entry => entry.AccountId));
        Assert.All(
            expected.Zip(asset.ExpenseAccounts),
            pair => Assert.Equal(pair.First.Descriptions, pair.Second.Descriptions));
    }

    private static void AssertIncome(DetailDto asset, params (Guid AccountId, string[] Descriptions)[] expected)
    {
        Assert.Equal(expected.Select(entry => entry.AccountId), asset.IncomeAccounts.Select(entry => entry.AccountId));
        Assert.All(
            expected.Zip(asset.IncomeAccounts),
            pair => Assert.Equal(pair.First.Descriptions, pair.Second.Descriptions));
    }

    private sealed class DeleteBeforeSave(string connectionString, params Guid[] accountIds) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            // The edit claim saves first; only the save that writes the links is interfered with.
            if (eventData.Context!.ChangeTracker.Entries<AssetExpenseAccount>().Any(entry => entry.State == EntityState.Added))
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                foreach (var accountId in accountIds)
                {
                    await using var command = new SqlCommand("DELETE FROM [Accounts] WHERE [Id] = @id", connection);
                    command.Parameters.AddWithValue("@id", accountId);
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
            }

            return result;
        }
    }

    private static Task<Guid> Accounts(HttpClient client, string description) =>
        Mortgages.MortgageTestSupport.CreateAccountAsync(client, description);

    public static TheoryData<string, string?, string?, string?, decimal?, string?> InvalidFields => new()
    {
        { "name", " ", null, "AUD", 100m, "2026-01-01" },
        { "description", "House", new string('d', 501), "AUD", 100m, "2026-01-01" },
        { "currencyCode", "House", null, "XXX", 100m, "2026-01-01" },
        { "valuations[0].value", "House", null, "AUD", -1m, "2026-01-01" },
        { "valuations[0].value", "House", null, "AUD", 1.001m, "2026-01-01" },
        { "valuations[0].valuationDate", "House", null, "AUD", 100m, "9999-01-01" },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    [Trait("Category", "SqlServer")]
    public async Task Invalid_input_is_a_field_error_before_the_edit_is_claimed(
        string field,
        string? name,
        string? description,
        string? currencyCode,
        decimal? value,
        string? date)
    {
        await AssertRejectedAsync(field, (_, editId) => Body(
            name,
            description,
            currencyCode,
            [Valuation(value!.Value, date!)],
            editId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task No_valuations_is_a_field_error() =>
        await AssertRejectedAsync("valuations", (_, editId) => Body(valuations: [], editId: editId));

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_unknown_valuation_id_is_a_field_error() =>
        await AssertRejectedAsync(
            "valuations[0].id",
            (_, editId) => Body(valuations: [Valuation(100m, "2026-01-01", Guid.NewGuid())], editId: editId));

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_assets_valuation_id_is_a_field_error()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var mine = await CreateAsync(client, Body("Mine"));
        var other = await CreateAsync(client, Body("Other"));
        var lease = await LeaseAsync(client, mine.Id);

        using var response = await SaveAsync(client, mine.Id, Body(
            valuations: [Valuation(other.Valuations[0])],
            editId: lease.EditId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("valuations[0].id", (await ProblemAsync(response)).Errors!.Keys);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_missing_edit_id_is_a_field_error() =>
        await AssertRejectedAsync("editId", (asset, _) => Body(valuations: [Valuation(asset.Valuations[0])]));

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_write_stores_nothing_and_leaves_the_edit_active()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Before"));
        var lease = await LeaseAsync(client, created.Id);
        var marker = $"Failing {Guid.NewGuid():N}";
        await QueryAsync(fixture, db => Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRawAsync(
            db.Database,
            "CREATE TRIGGER TR_Test_FailAssetUpdateAudit ON Audit AFTER INSERT AS "
            + "IF EXISTS (SELECT 1 FROM inserted WHERE [Description] LIKE '%Failing %') "
            + "THROW 50001, 'Test failure', 1;"));
        try
        {
            using var response = await SaveAsync(client, created.Id, Body(
                marker,
                valuations: [Valuation(500m, "2026-05-01")],
                editId: lease.EditId));

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            await QueryAsync(fixture, db => Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRawAsync(
                db.Database,
                "DROP TRIGGER TR_Test_FailAssetUpdateAudit"));
        }

        var listed = Assert.Single((await ListAsync(client)).Assets);
        Assert.Equal("Before", listed.Name);
        Assert.Equal(new LatestDto(100m, "2026-01-01"), listed.LatestValuation);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Equal(lease.EditId, await ActiveEditIdAsync(fixture, created.Id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_deleted_or_foreign_asset_is_not_found()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        using var other = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(owner, Body("Mine"));
        var lease = await LeaseAsync(owner, created.Id);

        using var foreign = await SaveAsync(other, created.Id, Body("Stolen", editId: lease.EditId));
        await AssertCodeAsync(foreign, HttpStatusCode.NotFound, "AssetNotFound");
        Assert.Equal("Mine", Assert.Single((await ListAsync(owner)).Assets).Name);

        using (var release = await ReleaseAsync(owner, created.Id, lease.EditId))
        using (var delete = await DeleteAsync(owner, created.Id))
        {
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        }

        using var gone = await SaveAsync(owner, created.Id, Body("Gone", editId: lease.EditId));
        await AssertCodeAsync(gone, HttpStatusCode.NotFound, "AssetNotFound");
    }

    private async Task AssertRejectedAsync(
        string field,
        Func<DetailDto, Guid, object> body)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Unchanged", valuations: [Valuation(100m)]));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, body(created, lease.EditId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(field, (await ProblemAsync(response)).Errors!.Keys);
        var listed = Assert.Single((await ListAsync(client)).Assets);
        Assert.Equal("Unchanged", listed.Name);
        Assert.Equal("AUD", listed.CurrencyCode);
        Assert.Equal(new LatestDto(100m, "2026-01-01"), listed.LatestValuation);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Single(await AuditsAsync(fixture, created.Id));
    }
}

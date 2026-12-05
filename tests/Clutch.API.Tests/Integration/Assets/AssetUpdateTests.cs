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
        var income = await Accounts(client, "Rent in");
        var expense = await Accounts(client, "Loan out");
        var created = await CreateAsync(client, Body("Flat"));
        Assert.Equal((null, null), (created.IncomeAccountId, created.ExpenseAccountId));
        Assert.Empty(created.IncomeDescriptions);

        var saved = await SaveRulesAsync(client, created, income, expense, "Rent", " Parking ", "Bond", "Storage");

        string[] expected = ["Rent", "Parking", "Bond", "Storage"];
        Assert.Equal(expected, saved.IncomeDescriptions);
        var stored = await StoredAsync(client, created.Id);
        Assert.Equal((income, expense), (stored.IncomeAccountId!.Value, stored.ExpenseAccountId!.Value));
        Assert.Equal(expected, stored.IncomeDescriptions);
        var audit = Assert.Single(await AuditsAsync(fixture, created.Id), row => row.EventCode == "AssetUpdate");
        Assert.Contains($"Income account changed from (none) to {income}.", audit.Description, StringComparison.Ordinal);
        Assert.Contains($"Expense account changed from (none) to {expense}.", audit.Description, StringComparison.Ordinal);
        Assert.Contains("Income descriptions added: Rent; Parking; Bond; Storage.", audit.Description, StringComparison.Ordinal);

        // Removing, reordering and clearing; one account may serve both.
        var changed = await SaveRulesAsync(client, saved, expense, expense, "Storage", "rent");
        Assert.Equal(["Storage", "rent"], (await StoredAsync(client, created.Id)).IncomeDescriptions);
        Assert.Equal(expense, changed.IncomeAccountId);

        await SaveRulesAsync(client, changed);
        var cleared = await StoredAsync(client, created.Id);
        Assert.Equal((null, null), (cleared.IncomeAccountId, cleared.ExpenseAccountId));
        Assert.Empty(cleared.IncomeDescriptions);
    }

    [Theory]
    [InlineData("incomeAccountId", true)]
    [InlineData("incomeAccountId", false)]
    [InlineData("expenseAccountId", true)]
    [InlineData("expenseAccountId", false)]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_or_an_unknown_account_is_refused_on_its_field(string field, bool anothersAccount)
    {
        using var other = await SignedInClientAsync(fixture.Factory);
        var accountId = anothersAccount ? await Accounts(other, "Theirs") : Guid.NewGuid();
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Flat"));
        var lease = await LeaseAsync(client, created.Id);

        using var response = await SaveAsync(client, created.Id, field == "incomeAccountId"
            ? RulesBody(created, lease.EditId, incomeAccountId: accountId)
            : RulesBody(created, lease.EditId, expenseAccountId: accountId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ProblemAsync(response)).Errors!;
        Assert.Equal([field], errors.Keys);
        Assert.Equal(["Choose one of your accounts"], errors[field]);
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
        Assert.Single(await AuditsAsync(fixture, created.Id));
    }

    [Theory]
    [InlineData("incomeDescriptions", 21, "Tenant")]
    [InlineData("incomeDescriptions[0]", 1, "Card 4111 1111 1111 1111")]
    [InlineData("incomeDescriptions[0]", 1, " ")]
    [InlineData("incomeDescriptions[1]", 2, "same")]
    [Trait("Category", "SqlServer")]
    public async Task An_invalid_income_description_is_refused_on_its_field(string field, int count, string text)
    {
        var descriptions = Enumerable.Range(0, count)
            .Select(index => count > 2 ? $"{text} {index}" : index == 0 ? text : text.ToUpperInvariant())
            .ToArray();

        await AssertRejectedAsync(field, (asset, editId) => RulesBody(asset, editId, null, null, descriptions));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_account_deleted_after_the_ownership_check_is_refused_on_both_fields_it_filled()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Accounts(client, "Going");
        var created = await CreateAsync(client, Body("Flat"));
        var lease = await LeaseAsync(client, created.Id);
        var owner = await QueryAsync(fixture, db => db.Assets
            .Where(asset => asset.Id == created.Id)
            .Select(asset => asset.OwnerUserId)
            .SingleAsync());
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(fixture.ConnectionString)
            .AddInterceptors(new DeleteBeforeSave(fixture.ConnectionString, accountId))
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
                new CashFlowRulesCandidate(accountId.ToString(), accountId.ToString(), [])),
            CancellationToken.None));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal(["expenseAccountId", "incomeAccountId"], exception.Errors!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(AssetEditState.Active, (await EditAsync(fixture, lease.EditId)).State);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_database_refuses_two_descriptions_with_one_key()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var created = await CreateAsync(client, Body("Flat"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(fixture, async db =>
        {
            db.Add(new AssetIncomeDescription(created.Id, "Rent", 0));
            db.Add(new AssetIncomeDescription(created.Id, "RENT", 1));
            return await db.SaveChangesAsync();
        }));

        Assert.Contains(
            "IX_AssetIncomeDescriptions_AssetId_DescriptionKey",
            exception.InnerException!.Message,
            StringComparison.Ordinal);
    }

    private sealed class DeleteBeforeSave(string connectionString, Guid accountId) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            // The edit claim saves first; only the save that writes the links is interfered with.
            if (eventData.Context!.ChangeTracker.Entries<Asset>().Any(entry => entry.State == EntityState.Modified))
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = new SqlCommand("DELETE FROM [Accounts] WHERE [Id] = @id", connection);
                command.Parameters.AddWithValue("@id", accountId);
                await command.ExecuteNonQueryAsync(cancellationToken);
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

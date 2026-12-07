using Clutch.API.Domain.Assets;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics.Metrics;
using System.Net;
using Clutch.API.Application.Accounts;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Audit;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Accounts;

// specs/044-delete-account/contracts/delete-account-api.md against SQL Server.
// Random account descriptions put a letter before the id: digits straight after "account" are
// rejected as an account number.
[Collection(SqlServerCollection.Name)]
public sealed class DeleteAccountTests(SqlServerFixture fixture)
{
    private const string FailTriggerName = "TR_Audit_FailAccountDelete_Test";

    private sealed record Counts(int Accounts, int Transactions, int Balances, int Reviews, int Rows);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_removes_the_account_and_its_data_and_writes_one_audit_row()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Doomed x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);
        var keptId = await Shared.CreateAccountAsync(client, "Kept account");
        var reviewId = await SeedDataAsync(fixture.Factory, client, accountId);
        var keptReviewId = await SeedDataAsync(fixture.Factory, client, keptId);
        var ownerUserId = await QueryAsync(fixture, db => db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.OwnerUserId)
            .SingleAsync());
        var earlierAudits = await AuditsAsync(accountId);

        using var response = await DeleteAsync(client, accountId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(new Counts(0, 0, 0, 0, 0), await CountsAsync(accountId, reviewId));
        Assert.Equal(new Counts(1, 2, 1, 1, 1), await CountsAsync(keptId, keptReviewId));
        var audit = Assert.Single(await AuditsAsync(accountId), row => row.EventCode == "AccountDelete");
        Assert.Equal(ownerUserId, audit.ActingUserId);
        Assert.StartsWith(
            $"Account {accountId} ({description}, AUD) was deleted with 2 transactions, 1 available balances and 1 import reviews.",
            audit.Description);
        Assert.Equal(earlierAudits.Count + 1, (await AuditsAsync(accountId)).Count);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Foreign_unknown_deleted_and_malformed_ids_are_not_found()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(owner, "Private account");
        var reviewId = await SeedDataAsync(fixture.Factory, owner, accountId);
        var goneId = await Shared.CreateAccountAsync(owner, "Deleted account");
        using var first = await DeleteAsync(owner, goneId);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using var intruder = await SignedInClientAsync(fixture.Factory);

        using var foreign = await DeleteAsync(intruder, accountId);
        using var unknown = await DeleteAsync(owner, Guid.NewGuid());
        using var deleted = await DeleteAsync(owner, goneId);
        using var malformed = await SendAsync(owner, HttpMethod.Delete, "/api/accounts/not-a-guid", null);

        foreach (var response in new[] { foreign, unknown, deleted })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("Account not found.", (await ProblemAsync(response)).Title);
        }

        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        Assert.Equal(new Counts(1, 2, 1, 1, 1), await CountsAsync(accountId, reviewId));
        Assert.DoesNotContain(await AuditsAsync(accountId), row => row.EventCode == "AccountDelete");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_requires_a_session_and_a_csrf_token()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(owner, "Protected account");
        using var anonymous = CreateClient(fixture.Factory);

        using var signedOut = await DeleteAsync(anonymous, accountId);
        using var noToken = await SendAsync(
            owner, HttpMethod.Delete, $"/api/accounts/{accountId}", null, withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.True(await QueryAsync(fixture, db => db.Accounts.AnyAsync(account => account.Id == accountId)));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_import_being_processed_refuses_the_delete_and_changes_nothing()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Busy account");
        var reviewId = await SeedDataAsync(fixture.Factory, client, accountId, processing: true);

        using var response = await DeleteAsync(client, accountId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("The account cannot be deleted.", body.GetProperty("title").GetString());
        Assert.Equal(
            "An import into this account is being processed. Try again when it has finished.",
            body.GetProperty("detail").GetString());
        Assert.Equal(new Counts(1, 2, 1, 1, 1), await CountsAsync(accountId, reviewId));
        Assert.DoesNotContain(await AuditsAsync(accountId), row => row.EventCode == "AccountDelete");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_import_claim_racing_the_delete_waits_and_claims_nothing_with_snapshot_reads()
    {
        // Read committed snapshot (the Azure SQL default) needs its own database.
        var databaseName = $"DeleteAccountRace_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };
        await ExecuteOnAsync(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await ExecuteOnAsync(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE");
            using var factory = new SqlServerFixture.TestApiFactory(target.ConnectionString);
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            }

            using var client = await SignedInClientAsync(factory);
            var accountId = await Shared.CreateAccountAsync(client, "Raced account");
            var reviewId = await SeedDataAsync(factory, client, accountId);
            string ownerUserId;
            await using (var db = CreateDbContext(target.ConnectionString))
            {
                ownerUserId = (await db.Accounts.Where(account => account.Id == accountId)
                    .Select(account => account.OwnerUserId)
                    .SingleAsync())!;
            }

            await using var claimDb = CreateDbContext(target.ConnectionString);
            var claims = new ImportStateService(
                claimDb, TimeProvider.System, NullLogger<ImportStateService>.Instance);
            Task<ImportCoordinationOutcome<Guid>>? claim = null;
            var claimWaited = false;
            // Runs between step 1b and the Processing check.
            var interceptor = new BeforeProcessingCheckInterceptor(async () =>
            {
                claim = Task.Run(() => claims.TryClaimProcessingAsync(
                    ownerUserId, reviewId, Guid.NewGuid(), DateTimeOffset.UtcNow, CancellationToken.None));
                claimWaited = await Task.WhenAny(claim, Task.Delay(TimeSpan.FromSeconds(2))) != claim;
            });
            await using var deleteDb = CreateDbContext(target.ConnectionString, interceptor);
            var service = new AccountService(deleteDb, TimeProvider.System, NullLogger<AccountService>.Instance);

            await service.DeleteAsync(ownerUserId, accountId, CancellationToken.None);

            Assert.NotNull(claim);
            Assert.True(claimWaited);
            Assert.False((await claim).IsSuccess);
            await using var verify = CreateDbContext(target.ConnectionString);
            Assert.False(await verify.Accounts.AnyAsync(account => account.Id == accountId));
            Assert.False(await verify.ImportReviews.AnyAsync(review => review.Id == reviewId));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await ExecuteOnAsync(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}];");
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_delete_changes_nothing_and_logs_the_account_id_without_the_description()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await Shared.CreateAccountAsync(client, "Wombat Account");
        var reviewId = await SeedDataAsync(factory, client, accountId);
        var mortgage = await Shared.CreateAsync(
            client, Shared.Body($"Linked {Guid.NewGuid():N}", accountId: accountId.ToString()));

        // The audit insert is saved after every delete and unlink.
        await ExecuteOnAsync(fixture.ConnectionString, $"""
            CREATE TRIGGER [{FailTriggerName}] ON [Audit] AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                THROW 51001, 'Injected audit failure.', 1;
            END
            """);
        try
        {
            using var response = await DeleteAsync(client, accountId);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("TR_Audit", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Wombat", body, StringComparison.Ordinal);
        }
        finally
        {
            await ExecuteOnAsync(
                fixture.ConnectionString,
                $"IF OBJECT_ID(N'[{FailTriggerName}]', N'TR') IS NOT NULL DROP TRIGGER [{FailTriggerName}];");
        }

        Assert.Equal(new Counts(1, 2, 1, 1, 1), await CountsAsync(accountId, reviewId));
        var kept = Assert.Single(await Shared.ListAsync(client));
        Assert.Equal((accountId, mortgage.Version), (kept.AccountId!.Value, kept.Version));
        Assert.Contains(
            provider.Entries,
            log => log.Category == typeof(AccountService).FullName
                && log.Text.Contains("could not be deleted", StringComparison.Ordinal)
                && log.Text.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.All(
            provider.Entries.Where(log => log.Category == typeof(AccountService).FullName),
            log => Assert.DoesNotContain("Wombat", log.Text));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requests_record_delete_outcomes()
    {
        var measured = new ConcurrentQueue<(string Instrument, object? Outcome)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == AccountMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
            measured.Enqueue((instrument.Name, tags[0].Value)));
        listener.Start();
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Measured account");
        var busyId = await Shared.CreateAccountAsync(client, "Measured busy account");
        await SeedDataAsync(fixture.Factory, client, busyId, processing: true);

        using var deleted = await DeleteAsync(client, accountId);
        using var gone = await DeleteAsync(client, accountId);
        using var busy = await DeleteAsync(client, busyId);

        foreach (var outcome in new[] { "success", "not_found", "import_processing" })
        {
            Assert.Contains(("clutch.account.delete.outcomes", (object?)outcome), measured);
        }
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Delete_unlinks_every_linked_mortgage_and_changes_nothing_else_on_it(int linked)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Offset to delete");
        var otherId = await Shared.CreateAccountAsync(client, "Other offset");
        var before = new List<Shared.MortgageDto>();
        for (var index = 0; index < linked; index++)
        {
            before.Add(await Shared.CreateAsync(
                client, Shared.Body($"Linked {index}", accountId: accountId.ToString())));
        }

        var unrelated = await Shared.CreateAsync(
            client, Shared.Body("Unrelated", accountId: otherId.ToString()));

        using var response = await DeleteAsync(client, accountId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var after = (await Shared.ListAsync(client)).ToDictionary(mortgage => mortgage.Id);
        Assert.Equal(linked + 1, after.Count);
        foreach (var mortgage in before)
        {
            var current = after[mortgage.Id];
            Assert.Null(current.AccountId);
            Assert.Equal(mortgage.Version + 1, current.Version);
            Assert.Equal(
                (mortgage.Name, mortgage.OpeningBalance, mortgage.Duration, mortgage.DisbursalDate, mortgage.PaymentFrequency),
                (current.Name, current.OpeningBalance, current.Duration, current.DisbursalDate, current.PaymentFrequency));
            Assert.Equal(mortgage.InterestRateChanges, current.InterestRateChanges);
        }

        Assert.Equal((otherId, unrelated.Version), (after[unrelated.Id].AccountId!.Value, after[unrelated.Id].Version));
        var audit = Assert.Single(await AuditsAsync(accountId), row => row.EventCode == "AccountDelete");
        var ids = linked == 0
            ? "none"
            : string.Join(", ", before.Select(mortgage => mortgage.Id).Order());
        Assert.EndsWith($" Mortgages unlinked: {ids}. Assets unlinked: none.", audit.Description);

        // An edit opened before the delete gets the existing version conflict.
        if (linked > 0)
        {
            using var stale = await SendAsync(
                client,
                HttpMethod.Put,
                $"/api/mortgages/{before[0].Id}",
                Shared.Body("Stale edit", version: before[0].Version));
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        }
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Delete_removes_the_account_from_asset_lists_and_keeps_everything_else(bool asIncome, bool asExpense)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Linked to assets");
        var firstId = await Shared.CreateAccountAsync(client, "Before");
        var lastId = await Shared.CreateAccountAsync(client, "After");
        var costFirstId = await Shared.CreateAccountAsync(client, "Cost before");
        var costLastId = await Shared.CreateAccountAsync(client, "Cost after");
        var assets = new List<Guid>();
        // One account cannot be income and expense on one asset, so with both the first asset links it as
        // income and the second as expense.
        foreach (var name in new[] { "First", "Second" })
        {
            var linkIncome = asIncome && (name == "First" || !asExpense);
            var linkExpense = asExpense && (name == "Second" || !asIncome);
            object?[] income = linkIncome
                ? [Income(firstId, "Rent"), Income(accountId, "Bond"), Income(lastId, "Storage")]
                : [Income(firstId, "Rent"), Income(lastId, "Storage")];
            object?[] expense = linkExpense
                ? [Expense(costFirstId, "Fuel"), Expense(accountId, "Tolls"), Expense(costLastId, "Council")]
                : [Expense(costFirstId, "Fuel"), Expense(costLastId, "Council")];
            var asset = await CreateAsync(client, Body(name));
            await SaveRulesAsync(client, asset, income, expense);
            assets.Add(asset.Id);
        }

        var unrelated = await CreateAsync(client, Body("Unrelated"));
        await SaveRulesAsync(client, unrelated, [Income(firstId, "Rent")], [Expense(lastId)]);

        using var response = await DeleteAsync(client, accountId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        foreach (var assetId in assets)
        {
            var stored = await StoredAsync(client, assetId);
            Assert.Equal([firstId, lastId], stored.IncomeAccounts.Select(entry => entry.AccountId));
            Assert.Equal(["Rent", "Storage"], stored.IncomeAccounts.SelectMany(entry => entry.Descriptions));
            Assert.Equal([costFirstId, costLastId], stored.ExpenseAccounts.Select(entry => entry.AccountId));
            Assert.Equal(["Fuel", "Council"], stored.ExpenseAccounts.SelectMany(entry => entry.Descriptions));
        }

        // The removed entry's descriptions went with it.
        Assert.False(await QueryAsync(fixture, db => db.Set<AssetIncomeAccountDescription>().AnyAsync(item =>
            item.Description == "Bond" && db.Set<AssetIncomeAccount>().Any(entry =>
                entry.Id == item.AssetIncomeAccountId && assets.Contains(entry.AssetId)))));
        Assert.False(await QueryAsync(fixture, db => db.Set<AssetExpenseAccountDescription>().AnyAsync(item =>
            item.Description == "Tolls" && db.Set<AssetExpenseAccount>().Any(entry =>
                entry.Id == item.AssetExpenseAccountId && assets.Contains(entry.AssetId)))));
        var kept = await StoredAsync(client, unrelated.Id);
        Assert.Equal(firstId, Assert.Single(kept.IncomeAccounts).AccountId);
        Assert.Equal(lastId, Assert.Single(kept.ExpenseAccounts).AccountId);
        var audit = Assert.Single(
            await AuditsAsync(accountId),
            row => row.EventCode == "AccountDelete");
        // Each asset once, even when the account was in both of its lists.
        Assert.EndsWith($" Assets unlinked: {string.Join(", ", assets.Order())}.", audit.Description);
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid accountId) =>
        SendAsync(client, HttpMethod.Delete, $"/api/accounts/{accountId}", null);

    // Two transactions, one available balance and one import review with one row.
    private static async Task<Guid> SeedDataAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client,
        Guid accountId,
        bool processing = false)
    {
        using var balance = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/accounts/{accountId}/available-balances",
            new { balanceDate = "2026-01-01", amount = 10m });
        Assert.Equal(HttpStatusCode.Created, balance.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = await db.Accounts.SingleAsync(item => item.Id == accountId);
        var now = DateTimeOffset.UtcNow;
        Assert.True(Clutch.API.Domain.Shared.Currency.TryGet("AUD", out var currency));
        foreach (var sequence in new[] { 1, 2 })
        {
            Assert.True(Transaction.TryCreate(
                accountId,
                new DateOnly(2026, 1, 1),
                "Seeded",
                1m,
                TransactionDirection.Incoming,
                null,
                sequence,
                currency!,
                now,
                out var transaction));
            db.Transactions.Add(transaction!);
        }

        var review = new ImportReview(
            Guid.NewGuid(), accountId, account.OwnerUserId!, now, now.AddHours(1), 1, "{}", null, "Seeded");
        review.AddRows([
            new ImportReviewRow(
                review.Id, 2, new DateOnly(2026, 1, 2), "Seeded", 1m, TransactionDirection.Incoming, false),
        ]);
        if (processing)
        {
            Assert.True(review.TryClaimProcessing(Guid.NewGuid(), now));
        }

        Assert.True(account.TryAcquireImport(review.Id));
        db.ImportReviews.Add(review);
        await db.SaveChangesAsync();
        return review.Id;
    }

    private Task<Counts> CountsAsync(Guid accountId, Guid reviewId) =>
        QueryAsync(fixture, async db => new Counts(
            await db.Accounts.CountAsync(account => account.Id == accountId),
            await db.Transactions.CountAsync(transaction => transaction.AccountId == accountId),
            await db.AccountAvailableBalances.CountAsync(balance => balance.AccountId == accountId),
            await db.ImportReviews.CountAsync(review => review.AccountId == accountId),
            await db.ImportReviewRows.CountAsync(row => row.ReviewId == reviewId)));

    // Rows that name the account id: only its deletion does.
    private Task<List<Audit>> AuditsAsync(Guid accountId)
    {
        var id = accountId.ToString();
        return QueryAsync(fixture, db => db.Audits
            .AsNoTracking()
            .Where(audit => audit.Description.Contains(id))
            .ToListAsync());
    }

    private static AppDbContext CreateDbContext(string connectionString, params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .AddInterceptors(interceptors)
            .Options);

    private static async Task ExecuteOnAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class BeforeProcessingCheckInterceptor(Func<Task> interference) : DbCommandInterceptor
    {
        private bool triggered;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!triggered
                && command.CommandText.Contains("EXISTS", StringComparison.Ordinal)
                && command.CommandText.Contains("[ImportReviews]", StringComparison.Ordinal))
            {
                triggered = true;
                await interference();
            }

            return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}

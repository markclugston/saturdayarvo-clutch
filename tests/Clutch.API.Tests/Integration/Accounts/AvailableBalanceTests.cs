using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Clutch.API.Application.AvailableBalances;
using Clutch.API.Domain.Audit;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Accounts;

// specs/034-account-available-balance/contracts/available-balances.md against SQL Server.
// Random account descriptions put a letter before the id: digits straight after "account" are
// rejected as an account number.
[Collection(SqlServerCollection.Name)]
public sealed class AvailableBalanceTests(SqlServerFixture fixture)
{
    private const string DuplicateMessage = "An available balance already exists for this date";
    private const string IndexName = "IX_AccountAvailableBalances_AccountId_BalanceDate";
    private const string FailInsertTriggerName = "TR_Audit_FailAvailableBalanceInsert_Test";

    private sealed record ItemDto(Guid Id, string BalanceDate, string Amount);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Created_entries_are_listed_newest_first_with_their_dates_and_amounts()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client);
        Assert.Empty(await ListAsync(client, accountId));

        var middle = await CreateAsync(client, accountId, "2026-02-01", -12.5m);
        var newest = await CreateAsync(client, accountId, "2026-03-01", 0m);
        var oldest = await CreateAsync(client, accountId, "2026-01-01", 1250.5m);

        Assert.Equal("-12.50", middle.Amount);
        Assert.Equal("0.00", newest.Amount);
        Assert.Equal("1250.50", oldest.Amount);
        Assert.Equal("2026-02-01", middle.BalanceDate);
        Assert.Equal([newest, middle, oldest], await ListAsync(client, accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_amount_follows_the_accounts_currency()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Yen account", "JPY");

        var created = await CreateAsync(client, accountId, "2026-01-01", -5000m);
        using var fraction = await PostAsync(client, accountId, new { balanceDate = "2026-01-02", amount = 5000.5m });

        Assert.Equal("-5000", created.Amount);
        await AssertErrorsAsync(fraction, ("amount", "JPY values have no decimal places"));
        Assert.Equal([created], await ListAsync(client, accountId));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("{}", "Enter an amount", "Enter a valid date")]
    [InlineData("""{"balanceDate":null,"amount":null}""", "Enter an amount", "Enter a valid date")]
    [InlineData("""{"balanceDate":20260101,"amount":"12.50"}""", "Enter an amount", "Enter a valid date")]
    [InlineData("""{"balanceDate":{},"amount":[1]}""", "Enter an amount", "Enter a valid date")]
    [InlineData("""{"balanceDate":"2999-01-01","amount":1.005}""", "Enter at most 2 decimal places", "Enter a date that is not in the future")]
    [InlineData("""{"balanceDate":"01/01/2026","amount":1e400}""", "Enter an amount between -999,999,999,999.99 and 999,999,999,999.99", "Enter a valid date")]
    [InlineData("""{"balanceDate":"","amount":-1e400}""", "Enter an amount between -999,999,999,999.99 and 999,999,999,999.99", "Enter a valid date")]
    public async Task Invalid_input_names_each_field_and_stores_nothing(
        string json,
        string amountMessage,
        string dateMessage)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Validation account");

        using var response = await PostAsync(client, accountId, JsonSerializer.Deserialize<JsonElement>(json));

        var problem = await AssertErrorsAsync(response, ("amount", amountMessage), ("balanceDate", dateMessage));
        Assert.Equal("The available balance is invalid.", problem.Title);
        Assert.Empty(await ListAsync(client, accountId));
        Assert.Empty(await AuditsAsync("Validation account"));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_date_that_is_not_text_is_rejected_as_invalid_and_stores_nothing(bool badByte)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Undecodable date account x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);

        using var response = await PostUndecodableDateAsync(client, accountId, badByte);

        await AssertErrorsAsync(response, ("balanceDate", "Enter a valid date"));
        Assert.Empty(await ListAsync(client, accountId));
        Assert.Empty(await AuditsAsync(description));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_second_entry_for_a_date_is_rejected_on_that_account_only()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Duplicate account");
        var otherId = await Shared.CreateAccountAsync(client, "Other account");
        var first = await CreateAsync(client, accountId, "2026-01-01", 10m);

        using var second = await PostAsync(client, accountId, new { balanceDate = "2026-01-01", amount = 20m });
        using var both = await PostAsync(client, accountId, new { balanceDate = "2026-01-01" });

        await AssertErrorsAsync(second, ("balanceDate", DuplicateMessage));
        await AssertErrorsAsync(both, ("amount", "Enter an amount"), ("balanceDate", DuplicateMessage));
        Assert.Equal([first], await ListAsync(client, accountId));
        await CreateAsync(client, otherId, "2026-01-01", 20m);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Simultaneous_entries_for_one_date_store_exactly_one()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Race account x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);

        for (var day = 1; day <= 5; day++)
        {
            var date = $"2026-01-0{day}";
            var responses = await Task.WhenAll(Enumerable.Range(1, 6).Select(amount =>
                PostAsync(client, accountId, new { balanceDate = date, amount })));

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            foreach (var response in responses.Where(response => response.StatusCode != HttpStatusCode.Created))
            {
                await AssertErrorsAsync(response, ("balanceDate", DuplicateMessage));
            }

            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        Assert.Equal(5, (await ListAsync(client, accountId)).Count);
        Assert.Equal(5, (await AuditsAsync(description)).Count);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Another_users_account_looks_like_an_unknown_one()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var description = $"Private account x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(owner, description);
        var entry = await CreateAsync(owner, accountId, "2026-01-01", 10m);
        using var intruder = await SignedInClientAsync(fixture.Factory);

        foreach (var target in new[] { accountId, Guid.NewGuid() })
        {
            using var list = await intruder.GetAsync(Path(target));
            using var create = await PostAsync(intruder, target, new { balanceDate = "2026-01-02", amount = 1m });
            // Ownership comes before validation, so a bad body reveals nothing either.
            using var invalid = await PostAsync(intruder, target, new { });

            foreach (var response in new[] { list, create, invalid })
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                var problem = await ProblemAsync(response);
                Assert.Equal("Account not found.", problem.Title);
                Assert.Null(problem.Errors);
            }
        }

        Assert.Equal([entry], await ListAsync(owner, accountId));
        Assert.Single(await AuditsAsync(description));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_endpoints_require_a_session_and_writes_require_a_csrf_token()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(owner, "Protected account");
        using var anonymous = CreateClient(fixture.Factory);
        var body = new { balanceDate = "2026-01-01", amount = 1m };

        using var anonymousList = await anonymous.GetAsync(Path(accountId));
        using var anonymousCreate = await PostAsync(anonymous, accountId, body);
        using var noToken = await SendAsync(owner, HttpMethod.Post, Path(accountId), body, withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCreate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Empty(await ListAsync(owner, accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Saving_writes_one_audit_row_for_the_acting_user()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Audited account x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);

        await CreateAsync(client, accountId, "2026-01-31", -12.5m);

        var audit = Assert.Single(await AuditsAsync(description));
        Assert.Equal("AvailableBalanceCreate", audit.EventCode);
        Assert.Equal(
            $"Available balance 2026-01-31 -12.50 AUD was added to account {description}.",
            audit.Description);
        var ownerUserId = await QueryAsync(fixture, db => db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.OwnerUserId)
            .SingleAsync());
        Assert.Equal(ownerUserId, audit.ActingUserId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_save_stores_nothing_and_logs_ids_without_the_amount()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await Shared.CreateAccountAsync(client, "Quokka Account");

        await ExecuteAsync($"""
            CREATE TRIGGER [{FailInsertTriggerName}] ON [Audit] AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                THROW 51001, 'Injected audit failure.', 1;
            END
            """);
        try
        {
            using var response = await PostAsync(
                client,
                accountId,
                new { balanceDate = "2026-01-01", amount = 7654321.09m });

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("TR_Audit", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("7654321", body, StringComparison.Ordinal);
        }
        finally
        {
            await ExecuteAsync(
                $"IF OBJECT_ID(N'[{FailInsertTriggerName}]', N'TR') IS NOT NULL DROP TRIGGER [{FailInsertTriggerName}];");
        }

        Assert.Empty(await ListAsync(client, accountId));
        Assert.Contains(
            provider.Entries,
            entry => entry.Category.StartsWith("Clutch.API.Application.AvailableBalances", StringComparison.Ordinal)
                && entry.Text.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("7654321", entry.Text);
            Assert.DoesNotContain("Quokka", entry.Text);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_removes_only_that_entry_then_reports_it_not_found()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Deletion account");
        var kept = await CreateAsync(client, accountId, "2026-01-01", 1m);
        var doomed = await CreateAsync(client, accountId, "2026-01-02", 2m);

        using var first = await DeleteAsync(client, accountId, doomed.Id);
        using var second = await DeleteAsync(client, accountId, doomed.Id);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        await AssertEntryNotFoundAsync(second);
        Assert.Equal([kept], await ListAsync(client, accountId));
        // The date is free again.
        await CreateAsync(client, accountId, "2026-01-02", 3m);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_refuses_foreign_unknown_and_mismatched_entries_alike()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var description = $"Kept account x{Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(owner, description);
        var otherId = await Shared.CreateAccountAsync(owner, "Sibling account");
        var entry = await CreateAsync(owner, accountId, "2026-01-01", 1m);
        using var intruder = await SignedInClientAsync(fixture.Factory);
        var intruderAccountId = await Shared.CreateAccountAsync(intruder, "Intruder account");

        using var foreign = await DeleteAsync(intruder, accountId, entry.Id);
        using var borrowed = await DeleteAsync(intruder, intruderAccountId, entry.Id);
        using var otherAccount = await DeleteAsync(owner, otherId, entry.Id);
        using var unknown = await DeleteAsync(owner, accountId, Guid.NewGuid());

        foreach (var response in new[] { foreign, borrowed, otherAccount, unknown })
        {
            await AssertEntryNotFoundAsync(response);
        }

        Assert.Equal([entry], await ListAsync(owner, accountId));
        Assert.Single(await AuditsAsync(description));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_requires_a_session_and_a_csrf_token()
    {
        using var owner = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(owner, "Protected deletion account");
        var entry = await CreateAsync(owner, accountId, "2026-01-01", 1m);
        using var anonymous = CreateClient(fixture.Factory);

        using var unauthorized = await DeleteAsync(anonymous, accountId, entry.Id);
        using var noToken = await SendAsync(
            owner, HttpMethod.Delete, $"{Path(accountId)}/{entry.Id}", null, withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal([entry], await ListAsync(owner, accountId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Delete_writes_one_audit_row_and_keeps_the_creation_row()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Deletion audit {Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);
        var entry = await CreateAsync(client, accountId, "2026-01-31", -12.5m);
        var created = Assert.Single(await AuditsAsync(description));

        using var response = await DeleteAsync(client, accountId, entry.Id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var audits = await AuditsAsync(description);
        Assert.Equal(["AvailableBalanceCreate", "AvailableBalanceDelete"], audits.Select(audit => audit.EventCode));
        Assert.Equal(created.Description, audits[0].Description);
        Assert.Equal(
            $"Available balance 2026-01-31 -12.50 AUD was deleted from account {description}.",
            audits[1].Description);
        Assert.Equal(created.ActingUserId, audits[1].ActingUserId);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Simultaneous_deletes_remove_the_entry_once()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var description = $"Delete race {Guid.NewGuid():N}";
        var accountId = await Shared.CreateAccountAsync(client, description);

        for (var day = 1; day <= 5; day++)
        {
            var entry = await CreateAsync(client, accountId, $"2026-01-0{day}", day);
            var responses = await Task.WhenAll(Enumerable.Range(0, 6)
                .Select(_ => DeleteAsync(client, accountId, entry.Id)));

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
            Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.NotFound));
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        Assert.Equal(
            5,
            (await AuditsAsync(description)).Count(audit => audit.EventCode == "AvailableBalanceDelete"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_delete_keeps_the_entry_and_logs_ids_without_the_amount()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await Shared.CreateAccountAsync(client, "Numbat Account");
        var entry = await CreateAsync(client, accountId, "2026-01-01", 8765432.1m);

        await ExecuteAsync($"""
            CREATE TRIGGER [{FailInsertTriggerName}] ON [Audit] AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                THROW 51001, 'Injected audit failure.', 1;
            END
            """);
        try
        {
            using var response = await DeleteAsync(client, accountId, entry.Id);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("TR_Audit", body, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await ExecuteAsync(
                $"IF OBJECT_ID(N'[{FailInsertTriggerName}]', N'TR') IS NOT NULL DROP TRIGGER [{FailInsertTriggerName}];");
        }

        Assert.Equal([entry], await ListAsync(client, accountId));
        Assert.Contains(
            provider.Entries,
            log => log.Category.StartsWith("Clutch.API.Application.AvailableBalances", StringComparison.Ordinal)
                && log.Text.Contains("could not be deleted", StringComparison.Ordinal)
                && log.Text.Contains(entry.Id.ToString(), StringComparison.Ordinal)
                && log.Text.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.All(provider.Entries, log =>
        {
            Assert.DoesNotContain("8765432", log.Text);
            Assert.DoesNotContain("Numbat", log.Text);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Requests_record_create_and_delete_outcomes_and_durations()
    {
        var measured = new ConcurrentQueue<(string Instrument, object? Outcome)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == AvailableBalanceMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
            measured.Enqueue((instrument.Name, tags[0].Value)));
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) =>
            measured.Enqueue((instrument.Name, tags[0].Value)));
        listener.Start();
        using var client = await SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Measured account");

        var entry = await CreateAsync(client, accountId, "2026-01-01", 1m);
        using var invalid = await PostAsync(client, accountId, new { });
        using var foreign = await PostAsync(client, Guid.NewGuid(), new { });
        using var deleted = await DeleteAsync(client, accountId, entry.Id);
        using var gone = await DeleteAsync(client, accountId, entry.Id);

        foreach (var (operation, outcome) in new[]
        {
            ("create", "success"), ("create", "invalid"), ("create", "not_found"),
            ("delete", "success"), ("delete", "not_found"),
        })
        {
            Assert.Contains(($"clutch.available_balance.{operation}.outcomes", (object?)outcome), measured);
            Assert.Contains(($"clutch.available_balance.{operation}.duration", (object?)outcome), measured);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_adds_the_table_and_unique_index_and_rolls_back_without_touching_other_data()
    {
        var databaseName = $"AvailableBalanceMigration_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await ExecuteOnAsync(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            var migrations = db.Database.GetMigrations().ToList();
            var index = migrations.FindIndex(name => name.EndsWith("_AddAccountAvailableBalances", StringComparison.Ordinal));
            Assert.True(index > 0);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[index - 1]);
            var auditId = Guid.NewGuid();
            db.Audits.Add(new Audit("user", DateTimeOffset.UtcNow, "Test", $"Kept {auditId}"));
            await db.SaveChangesAsync();

            await migrator.MigrateAsync(migrations[index]);

            Assert.Equal("AccountId, BalanceDate", await ScalarAsync<string>(db, $"""
                SELECT STRING_AGG(c.[name], ', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS [Value]
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.index_id = i.index_id
                JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.column_id = ic.column_id
                WHERE i.[name] = {IndexName} AND i.is_unique = 1 AND ic.is_included_column = 0
                """));
            Assert.Equal("Amount", await ScalarAsync<string>(db, $"""
                SELECT c.[name] AS [Value]
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.index_id = i.index_id
                JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.column_id = ic.column_id
                WHERE i.[name] = {IndexName} AND ic.is_included_column = 1
                """));
            // NO_ACTION, as Transactions.AccountId.
            Assert.Equal("NO_ACTION", await ScalarAsync<string>(db, $"""
                SELECT delete_referential_action_desc COLLATE DATABASE_DEFAULT AS [Value]
                FROM sys.foreign_keys
                WHERE parent_object_id = OBJECT_ID(N'dbo.AccountAvailableBalances')
                """));

            await migrator.MigrateAsync(migrations[index - 1]);

            Assert.Equal(0, await ScalarAsync<int>(
                db,
                $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'AccountAvailableBalances'"));
            Assert.Equal(1, await db.Audits.CountAsync());
        }
        finally
        {
            await ExecuteOnAsync(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static string Path(Guid accountId) => $"/api/accounts/{accountId}/available-balances";

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid accountId, object body) =>
        SendAsync(client, HttpMethod.Post, Path(accountId), body);

    /// <summary>
    /// Posts a date that cannot be decoded as text: the byte 0xFF, which is never valid in UTF-8,
    /// or else an escaped surrogate with no partner.
    /// </summary>
    private static async Task<HttpResponseMessage> PostUndecodableDateAsync(
        HttpClient client,
        Guid accountId,
        bool badByte)
    {
        var body = Encoding.UTF8.GetBytes(
            $$"""{"balanceDate":"{{(badByte ? "?" : "\\uD800")}}","amount":1}""");
        if (badByte)
        {
            body[Array.IndexOf(body, (byte)'?')] = 0xFF;
        }

        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var token = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>();
        using var request = new HttpRequestMessage(HttpMethod.Post, Path(accountId))
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new("application/json");
        request.Headers.Add("X-CSRF-TOKEN", token.GetProperty("requestToken").GetString());
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid accountId, Guid entryId) =>
        SendAsync(client, HttpMethod.Delete, $"{Path(accountId)}/{entryId}", null);

    private static async Task AssertEntryNotFoundAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal("Available balance not found.", problem.Title);
        Assert.Null(problem.Errors);
    }

    private static async Task<ItemDto> CreateAsync(HttpClient client, Guid accountId, string date, decimal amount)
    {
        using var response = await PostAsync(client, accountId, new { balanceDate = date, amount });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<ItemDto>())!;
        Assert.Equal($"{Path(accountId)}/{item.Id}", response.Headers.Location?.OriginalString);
        return item;
    }

    private static async Task<List<ItemDto>> ListAsync(HttpClient client, Guid accountId)
    {
        using var response = await client.GetAsync(Path(accountId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ItemDto>>())!;
    }

    private static async Task<Shared.ProblemDto> AssertErrorsAsync(
        HttpResponseMessage response,
        params (string Field, string Message)[] expected)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(
            expected.Select(error => $"{error.Field}: {error.Message}").Order(StringComparer.Ordinal),
            problem.Errors!
                .Select(error => $"{error.Key}: {string.Join('|', error.Value)}")
                .Order(StringComparer.Ordinal));
        return problem;
    }

    private Task<List<Audit>> AuditsAsync(string accountDescription) =>
        QueryAsync(fixture, db => db.Audits
            .AsNoTracking()
            .Where(audit => audit.EventCode.StartsWith("AvailableBalance")
                && audit.Description.Contains(accountDescription))
            .OrderBy(audit => audit.OccurredAtUtc)
            .ToListAsync());

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(sql);
    }

    private static Task<T> ScalarAsync<T>(AppDbContext db, FormattableString sql) =>
        db.Database.SqlQuery<T>(sql).SingleAsync();

    private static async Task ExecuteOnAsync(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

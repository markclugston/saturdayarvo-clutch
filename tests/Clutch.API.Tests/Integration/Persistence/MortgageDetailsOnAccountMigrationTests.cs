using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/069-mortgage-details-on-account/data-model.md "Migration MortgageDetailsOnAccount".
[Collection(SqlServerCollection.Name)]
public sealed class MortgageDetailsOnAccountMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261206054850_AssetExpenseAccountDescriptions";
    private const string Migration = "20261210232529_MortgageDetailsOnAccount";

    private sealed record AccountRow(
        Guid Id,
        decimal? MortgageOpeningBalance,
        DateOnly? MortgageDisbursalDate,
        int? MortgageDuration,
        string? MortgagePaymentFrequency,
        int MortgageVersion);

    private sealed record RateRow(Guid AccountId, decimal NewInterestRate, DateOnly EffectiveDate);

    private sealed record AuditRow(string ActingUserId, string EventCode, string Description);

    private sealed record DownMortgageRow(Guid Id, Guid? AccountId, string Name, string NameKey, decimal OpeningBalance);

    private sealed record DownRateRow(Guid MortgageId, decimal NewInterestRate, DateOnly EffectiveDate);

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Up_copies_the_earliest_mortgage_per_account_discards_the_rest_and_audits_each_discard()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var owner = await AddOwnerAsync(dbContext);
            var other = await AddOwnerAsync(dbContext);
            var linked = await AddAccountAsync(dbContext, owner, "Owner Occupier");
            var second = await AddAccountAsync(dbContext, owner, "Investment");
            var plain = await AddAccountAsync(dbContext, owner, "Everyday");
            var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

            // The earliest created mortgage of an account is kept, whatever its name or id.
            var kept = await AddMortgageAsync(dbContext, owner, "Zeta kept", linked, start, 650000.55m, 360, "2023-11-29", "Monthly");
            var extra = await AddMortgageAsync(dbContext, owner, "Alpha extra", linked, start.AddDays(1), 1m, 12, "2024-01-01", "Weekly");
            var unlinked = await AddMortgageAsync(dbContext, owner, "Loose", null, start, 5m, 6, "2024-02-02", "Fortnightly");
            var sibling = await AddMortgageAsync(dbContext, owner, "Second account loan", second, start, 99.99m, 24, "2022-05-06", "Fortnightly");
            await AddRateAsync(dbContext, kept, 6.49m, "2023-11-29");
            await AddRateAsync(dbContext, kept, 5.99m, "2024-05-01");
            await AddRateAsync(dbContext, extra, 4m, "2024-01-01");
            await AddRateAsync(dbContext, unlinked, 3m, "2024-02-02");
            await AddRateAsync(dbContext, sibling, 7.25m, "2022-05-06");
            var auditsBefore = await dbContext.Audits.CountAsync();

            await dbContext.Database.MigrateAsync(Migration);

            var accounts = (await dbContext.Database
                .SqlQuery<AccountRow>($"SELECT [Id], [MortgageOpeningBalance], [MortgageDisbursalDate], [MortgageDuration], [MortgagePaymentFrequency], [MortgageVersion] FROM [Accounts]")
                .ToListAsync()).ToDictionary(row => row.Id);
            Assert.Equal(
                new AccountRow(linked, 650000.55m, new DateOnly(2023, 11, 29), 360, "Monthly", 1),
                accounts[linked]);
            Assert.Equal(
                new AccountRow(second, 99.99m, new DateOnly(2022, 5, 6), 24, "Fortnightly", 1),
                accounts[second]);
            Assert.Equal(new AccountRow(plain, null, null, null, null, 0), accounts[plain]);

            var rates = await dbContext.Database
                .SqlQuery<RateRow>($"SELECT [AccountId], [NewInterestRate], [EffectiveDate] FROM [MortgageInterestRateChanges] ORDER BY [AccountId], [EffectiveDate]")
                .ToListAsync();
            Assert.Equal(
                new[]
                {
                    new RateRow(linked, 6.49m, new DateOnly(2023, 11, 29)),
                    new RateRow(linked, 5.99m, new DateOnly(2024, 5, 1)),
                    new RateRow(second, 7.25m, new DateOnly(2022, 5, 6)),
                }.OrderBy(row => row.AccountId).ThenBy(row => row.EffectiveDate),
                rates.OrderBy(row => row.AccountId).ThenBy(row => row.EffectiveDate));
            Assert.Equal(0, await dbContext.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'Mortgages'").SingleAsync());

            var discards = await dbContext.Database
                .SqlQuery<AuditRow>($"SELECT [ActingUserId], [EventCode], [Description] FROM [Audit] WHERE [EventCode] = 'MortgageDiscard'")
                .ToListAsync();
            Assert.Equal(auditsBefore + 2, await dbContext.Audits.CountAsync());
            Assert.Equal(2, discards.Count);
            var discardedExtra = Assert.Single(discards, row => row.Description.Contains("Alpha extra"));
            Assert.Equal(owner, discardedExtra.ActingUserId);
            Assert.Contains(extra.ToString(), discardedExtra.Description);
            Assert.Contains(linked.ToString(), discardedExtra.Description);
            Assert.Contains(kept.ToString(), discardedExtra.Description);
            var discardedLoose = Assert.Single(discards, row => row.Description.Contains("Loose"));
            Assert.Contains(unlinked.ToString(), discardedLoose.Description);
            Assert.Contains("no account", discardedLoose.Description);
            Assert.DoesNotContain(discards, row => row.ActingUserId == other);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Up_and_down_work_on_an_empty_database()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);

            await dbContext.Database.MigrateAsync(Migration);

            Assert.Equal(0, await dbContext.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM [MortgageInterestRateChanges]").SingleAsync());
            Assert.Equal(1, await dbContext.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] = 'CK_Accounts_MortgageDetailsAllOrNone'").SingleAsync());

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(0, await dbContext.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM [Mortgages]").SingleAsync());
            Assert.Equal(0, await dbContext.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.Accounts') AND [name] LIKE 'Mortgage%'").SingleAsync());
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_check_constraint_refuses_partial_details()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(Migration);
            var owner = await AddOwnerAsync(dbContext);
            var account = await AddAccountAsync(dbContext, owner, "Partial");

            await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Accounts] SET [MortgageOpeningBalance] = 1 WHERE [Id] = {account}"));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Down_restores_one_mortgage_per_account_with_details_and_moves_the_rate_changes_back()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(Migration);
            var owner = await AddOwnerAsync(dbContext);
            // Two accounts whose descriptions clash once the case is ignored.
            var first = await AddAccountAsync(dbContext, owner, "Home Loan");
            var second = await AddAccountAsync(dbContext, owner, "HOME LOAN");
            var without = await AddAccountAsync(dbContext, owner, "No details");
            foreach (var account in new[] { first, second })
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE [Accounts] SET [MortgageOpeningBalance] = {1234.56m}, [MortgageDisbursalDate] = {new DateOnly(2024, 1, 1)},
                        [MortgageDuration] = {12}, [MortgagePaymentFrequency] = {"Monthly"}, [MortgageVersion] = 3
                    WHERE [Id] = {account}
                    """);
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO [MortgageInterestRateChanges] ([Id], [AccountId], [NewInterestRate], [EffectiveDate])
                    VALUES ({Guid.NewGuid()}, {account}, {5.5m}, {new DateOnly(2024, 1, 1)})
                    """);
            }

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            var mortgages = await dbContext.Database
                .SqlQuery<DownMortgageRow>($"SELECT [Id], [AccountId], [Name], [NameKey], [OpeningBalance] FROM [Mortgages]")
                .ToListAsync();
            Assert.Equal(2, mortgages.Count);
            Assert.DoesNotContain(mortgages, row => row.AccountId == without);
            Assert.Equal(2, mortgages.Select(row => row.NameKey).Distinct().Count());
            Assert.All(mortgages, row =>
            {
                Assert.Equal(1234.56m, row.OpeningBalance);
                Assert.StartsWith("Home Loan", row.Name, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(NameKey.For(row.Name), row.NameKey);
            });
            var rates = await dbContext.Database
                .SqlQuery<DownRateRow>($"SELECT [MortgageId], [NewInterestRate], [EffectiveDate] FROM [MortgageInterestRateChanges]")
                .ToListAsync();
            Assert.Equal(mortgages.Select(row => row.Id).Order(), rates.Select(row => row.MortgageId).Order());
            Assert.All(rates, row => Assert.Equal(5.5m, row.NewInterestRate));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Audit_rows_are_never_changed_or_removed_by_up_or_down()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var owner = await AddOwnerAsync(dbContext);
            await AddMortgageAsync(
                dbContext, owner, "Loose", null, DateTimeOffset.UtcNow, 1m, 6, "2024-02-02", "Monthly");
            var before = await dbContext.Database
                .SqlQuery<AuditRow>($"SELECT [ActingUserId], [EventCode], [Description] FROM [Audit]")
                .ToListAsync();

            await dbContext.Database.MigrateAsync(Migration);
            await dbContext.Database.MigrateAsync(PrecedingMigration);

            var after = await dbContext.Database
                .SqlQuery<AuditRow>($"SELECT [ActingUserId], [EventCode], [Description] FROM [Audit]")
                .ToListAsync();
            Assert.All(before, row => Assert.Contains(row, after));
            Assert.Single(after, row => row.EventCode == "MortgageDiscard");
        });
    }

    private static async Task<Guid> AddAccountAsync(AppDbContext dbContext, string owner, string description)
    {
        var id = Guid.NewGuid();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [Accounts] ([Id], [OwnerUserId], [Description], [CurrencyCode]) VALUES ({id}, {owner}, {description}, {"AUD"})");
        return id;
    }

    private static async Task<Guid> AddMortgageAsync(
        AppDbContext dbContext,
        string owner,
        string name,
        Guid? accountId,
        DateTimeOffset createdAtUtc,
        decimal openingBalance,
        int duration,
        string disbursalDate,
        string frequency)
    {
        var id = Guid.NewGuid();
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [Mortgages] ([Id], [OwnerUserId], [Name], [NameKey], [OpeningBalance], [Duration], [DisbursalDate],
                [PaymentFrequency], [CreatedAtUtc], [Version], [AccountId])
            VALUES ({id}, {owner}, {name}, {NameKey.For(name)}, {openingBalance}, {duration}, {DateOnly.Parse(disbursalDate)},
                {frequency}, {createdAtUtc}, {1}, {accountId})
            """);
        return id;
    }

    private static Task AddRateAsync(AppDbContext dbContext, Guid mortgageId, decimal rate, string date) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [MortgageInterestRateChanges] ([Id], [MortgageId], [NewInterestRate], [EffectiveDate])
            VALUES ({Guid.NewGuid()}, {mortgageId}, {rate}, {DateOnly.Parse(date)})
            """);

    private static async Task<string> AddOwnerAsync(AppDbContext dbContext)
    {
        var id = Guid.NewGuid().ToString("N");
        var email = $"{id}@example.test";
        dbContext.Users.Add(new ApplicationUser
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
        });
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        return id;
    }

    private async Task WithDatabaseAsync(Func<AppDbContext, Task> action)
    {
        var databaseName = $"MortgageOnAccount_{Guid.NewGuid():N}";
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };
        await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(target.ConnectionString)
            .Options);
        await ExecuteOnServerAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            await action(dbContext);
        }
        finally
        {
            await ExecuteOnServerAsync(
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private async Task ExecuteOnServerAsync(string commandText)
    {
        var master = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

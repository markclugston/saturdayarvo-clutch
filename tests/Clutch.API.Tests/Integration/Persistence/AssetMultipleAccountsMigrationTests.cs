using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/056-asset-multiple-accounts/research.md R2.
[Collection(SqlServerCollection.Name)]
public sealed class AssetMultipleAccountsMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261205224322_AssetCashFlowRules";
    private const string Owner = "migration-owner";
    private static readonly Guid Income = Guid.Parse("a0000000-0000-0000-0000-000000000001");
    private static readonly Guid Expense = Guid.Parse("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid Linked = Guid.Parse("b0000000-0000-0000-0000-000000000001");
    private static readonly Guid NoIncome = Guid.Parse("b0000000-0000-0000-0000-000000000002");

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_carries_the_rules_over_and_can_be_rolled_back_and_applied_again()
    {
        var databaseName = $"AssetMultipleAccounts_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            await SeedAsync(target.ConnectionString);

            await dbContext.Database.MigrateAsync();
            await AssertCarriedOverAsync(dbContext);

            await dbContext.Database.MigrateAsync(PrecedingMigration);
            Assert.Equal(1, await CountAsync(dbContext, $"""
                SELECT COUNT(*) AS [Value] FROM Assets
                WHERE Id = {Linked} AND IncomeAccountId = {Income} AND ExpenseAccountId = {Expense}
                """));
            Assert.Equal(1, await CountAsync(dbContext, $"""
                SELECT COUNT(*) AS [Value] FROM Assets
                WHERE Id = {NoIncome} AND IncomeAccountId IS NULL AND ExpenseAccountId IS NULL
                """));
            Assert.Equal(5, await CountAsync(dbContext, $"""
                SELECT COUNT(*) AS [Value] FROM AssetIncomeDescriptions
                WHERE AssetId = {Linked} AND Position < 5
                """));
            Assert.Equal(0, await CountAsync(dbContext, $"""
                SELECT COUNT(*) AS [Value] FROM sys.tables
                WHERE [name] IN ('AssetIncomeAccounts', 'AssetIncomeAccountDescriptions', 'AssetExpenseAccounts')
                """));

            await dbContext.Database.MigrateAsync();
            await AssertCarriedOverAsync(dbContext);
        }
        finally
        {
            await Execute(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    // One asset with both links and 7 descriptions, stored out of order and with gaps; one with
    // descriptions and no account.
    private static Task SeedAsync(string connectionString) => Execute(connectionString, $"""
        INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
        VALUES ('{Owner}', 0, 0, 0, 0, 0);
        INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode)
        VALUES ('{Income}', '{Owner}', 'In', 'AUD'), ('{Expense}', '{Owner}', 'Out', 'AUD');
        INSERT INTO Assets (Id, OwnerUserId, Name, NameKey, CurrencyCode, CreatedAtUtc, IncomeAccountId, ExpenseAccountId)
        VALUES ('{Linked}', '{Owner}', 'Linked', 'LINKED', 'AUD', SYSUTCDATETIME(), '{Income}', '{Expense}'),
            ('{NoIncome}', '{Owner}', 'Bare', 'BARE', 'AUD', SYSUTCDATETIME(), NULL, NULL);
        INSERT INTO AssetIncomeDescriptions (Id, AssetId, Description, DescriptionKey, Position)
        SELECT NEWID(), '{Linked}', CONCAT('d', Position), CONCAT('D', Position), Position
        FROM (VALUES (12), (1), (3), (5), (7), (9), (11)) AS item (Position);
        INSERT INTO AssetIncomeDescriptions (Id, AssetId, Description, DescriptionKey, Position)
        VALUES (NEWID(), '{NoIncome}', 'orphan', 'ORPHAN', 0);
        """);

    private static async Task AssertCarriedOverAsync(AppDbContext dbContext)
    {
        var income = Assert.Single(await dbContext.Set<Domain.Assets.AssetIncomeAccount>()
            .AsNoTracking()
            .Include(entry => entry.Descriptions)
            .ToListAsync());
        Assert.Equal((Linked, Income, 0), (income.AssetId, income.AccountId, income.Position));
        Assert.Equal(["d1", "d3", "d5", "d7", "d9"], income.OrderedDescriptions());
        Assert.Equal([0, 1, 2, 3, 4], income.Descriptions.Select(item => item.Position).Order());
        Assert.Equal(["D1", "D3", "D5", "D7", "D9"], income.Descriptions.Select(item => item.DescriptionKey).Order());

        var expense = Assert.Single(await dbContext.Set<Domain.Assets.AssetExpenseAccount>().AsNoTracking().ToListAsync());
        Assert.Equal((Linked, Expense, 0), (expense.AssetId, expense.AccountId, expense.Position));
        Assert.Equal(0, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'dbo.Assets') AND [name] IN ('IncomeAccountId', 'ExpenseAccountId')
            """));
        Assert.Equal(0, await CountAsync(dbContext,
            $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'AssetIncomeDescriptions'"));
        Assert.Equal(5, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.foreign_keys
            WHERE [parent_object_id] IN (OBJECT_ID(N'dbo.AssetIncomeAccounts'),
                    OBJECT_ID(N'dbo.AssetIncomeAccountDescriptions'), OBJECT_ID(N'dbo.AssetExpenseAccounts'))
                AND delete_referential_action_desc = 'CASCADE'
            """));
    }

    private static Task<int> CountAsync(AppDbContext dbContext, FormattableString query) =>
        dbContext.Database.SqlQuery<int>(query).SingleAsync();

    private static async Task Execute(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/057-expense-descriptions/data-model.md "Migration".
[Collection(SqlServerCollection.Name)]
public sealed class AssetExpenseAccountDescriptionsMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261206003009_AssetMultipleAccounts";
    private const string Owner = "migration-owner";
    private static readonly Guid Expense = Guid.Parse("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid Linked = Guid.Parse("b0000000-0000-0000-0000-000000000001");

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_adds_an_empty_table_beside_existing_entries_and_can_be_rolled_back_and_applied_again()
    {
        var databaseName = $"AssetExpenseDescriptions_{Guid.NewGuid():N}";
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
            await AssertEmptyTableBesideEntryAsync(dbContext);

            await dbContext.Database.MigrateAsync(PrecedingMigration);
            Assert.Equal(0, await CountAsync(dbContext,
                $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'AssetExpenseAccountDescriptions'"));
            Assert.Equal(1, await CountAsync(dbContext,
                $"SELECT COUNT(*) AS [Value] FROM AssetExpenseAccounts WHERE AssetId = {Linked}"));

            await dbContext.Database.MigrateAsync();
            await AssertEmptyTableBesideEntryAsync(dbContext);
        }
        finally
        {
            await Execute(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static Task SeedAsync(string connectionString) => Execute(connectionString, $"""
        INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
        VALUES ('{Owner}', 0, 0, 0, 0, 0);
        INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode)
        VALUES ('{Expense}', '{Owner}', 'Out', 'AUD');
        INSERT INTO Assets (Id, OwnerUserId, Name, NameKey, CurrencyCode, CreatedAtUtc)
        VALUES ('{Linked}', '{Owner}', 'Linked', 'LINKED', 'AUD', SYSUTCDATETIME());
        INSERT INTO AssetExpenseAccounts (Id, AssetId, AccountId, Position)
        VALUES (NEWID(), '{Linked}', '{Expense}', 0);
        """);

    private static async Task AssertEmptyTableBesideEntryAsync(AppDbContext dbContext)
    {
        var entry = Assert.Single(await dbContext.Set<Domain.Assets.AssetExpenseAccount>()
            .AsNoTracking()
            .Include(item => item.Descriptions)
            .ToListAsync());
        Assert.Equal((Linked, Expense, 0), (entry.AssetId, entry.AccountId, entry.Position));
        Assert.Empty(entry.Descriptions);
        Assert.Equal(0, await CountAsync(dbContext,
            $"SELECT COUNT(*) AS [Value] FROM AssetExpenseAccountDescriptions"));
        Assert.Equal(1, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.foreign_keys
            WHERE [parent_object_id] = OBJECT_ID(N'dbo.AssetExpenseAccountDescriptions')
                AND delete_referential_action_desc = 'CASCADE'
            """));
        Assert.Equal(2, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.indexes
            WHERE [object_id] = OBJECT_ID(N'dbo.AssetExpenseAccountDescriptions')
                AND is_unique = 1 AND is_primary_key = 0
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

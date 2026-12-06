using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/055-asset-account-links/data-model.md "Migration AssetCashFlowRules".
[Collection(SqlServerCollection.Name)]
public sealed class AssetCashFlowRulesMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261205005550_RemoveImportNumberFormat";
    private const string RulesMigration = "20261205224322_AssetCashFlowRules";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_adds_the_rules_and_can_be_rolled_back_and_applied_again()
    {
        var databaseName = $"AssetCashFlowRules_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);

            await dbContext.Database.MigrateAsync(RulesMigration);
            await AssertSchemaAsync(dbContext);

            await dbContext.Database.MigrateAsync(PrecedingMigration);
            Assert.Equal(0, await CountAsync(dbContext, $"""
                SELECT COUNT(*) AS [Value] FROM sys.columns
                WHERE [object_id] = OBJECT_ID(N'dbo.Assets') AND [name] IN ('IncomeAccountId', 'ExpenseAccountId')
                """));
            Assert.Equal(0, await CountAsync(dbContext,
                $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'AssetIncomeDescriptions'"));

            await dbContext.Database.MigrateAsync(RulesMigration);
            await AssertSchemaAsync(dbContext);
        }
        finally
        {
            await Execute(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static async Task AssertSchemaAsync(AppDbContext dbContext)
    {
        Assert.Equal(2, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'dbo.Assets') AND [name] IN ('IncomeAccountId', 'ExpenseAccountId')
                AND is_nullable = 1 AND TYPE_NAME(user_type_id) = 'uniqueidentifier'
            """));
        Assert.Equal(2, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.foreign_keys
            WHERE [name] IN ('FK_Assets_Accounts_IncomeAccountId', 'FK_Assets_Accounts_ExpenseAccountId')
                AND delete_referential_action_desc = 'NO_ACTION'
            """));
        Assert.Equal(1, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.foreign_keys
            WHERE [name] = 'FK_AssetIncomeDescriptions_Assets_AssetId' AND delete_referential_action_desc = 'CASCADE'
            """));
        Assert.Equal(2, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.indexes
            WHERE [name] IN ('IX_Assets_IncomeAccountId', 'IX_Assets_ExpenseAccountId')
            """));
        Assert.Equal(2, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.indexes
            WHERE [name] IN ('IX_AssetIncomeDescriptions_AssetId_DescriptionKey', 'IX_AssetIncomeDescriptions_AssetId_Position')
                AND is_unique = 1
            """));
        Assert.Equal(1, await CountAsync(dbContext, $"""
            SELECT COUNT(*) AS [Value] FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'dbo.AssetIncomeDescriptions') AND [name] = 'DescriptionKey'
                AND collation_name = 'Latin1_General_100_BIN2' AND max_length = 200 AND is_nullable = 0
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

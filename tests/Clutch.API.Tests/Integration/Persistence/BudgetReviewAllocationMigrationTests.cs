using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetReviewAllocationMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261210232529_MortgageDetailsOnAccount";
    private const string BudgetMigration = "20261211200544_BudgetReviewAllocation";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_adds_the_nullable_allocation_and_budgets_and_down_removes_only_them()
    {
        var databaseName = $"BudgetReviewAllocation_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var transactionColumnsBefore = await ColumnNamesAsync(dbContext, "Transactions");

            await dbContext.Database.MigrateAsync(BudgetMigration);

            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.Transactions') AND [name] = 'CategoryNodeId' AND is_nullable = 1"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE [name] = 'FK_Transactions_CategoryNodes_CategoryNodeId' AND delete_referential_action_desc = 'SET_NULL'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE [name] = 'FK_CategoryBudgets_CategoryNodes_CategoryNodeId' AND delete_referential_action_desc = 'CASCADE'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [parent_object_id] = OBJECT_ID(N'dbo.CategoryBudgets') AND [name] = 'CK_CategoryBudgets_NonNegativeAmount'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.CategoryBudgets') AND is_unique = 1 AND [name] = 'IX_CategoryBudgets_CategoryNodeId'"));
            Assert.Equal(
                transactionColumnsBefore.Append("CategoryNodeId").Order().ToList(),
                await ColumnNamesAsync(dbContext, "Transactions"));
            // One budget per category, for every month.
            Assert.DoesNotContain("Month", await ColumnNamesAsync(dbContext, "CategoryBudgets"));

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'CategoryBudgets'"));
            Assert.Equal(transactionColumnsBefore, await ColumnNamesAsync(dbContext, "Transactions"));
        }
        finally
        {
            await Execute(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static async Task<int> Count(AppDbContext dbContext, string sql) =>
        await dbContext.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static async Task<List<string>> ColumnNamesAsync(AppDbContext dbContext, string table) =>
        await dbContext.Database.SqlQuery<string>(
            $"SELECT [name] AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID({"dbo." + table}) ORDER BY [name]")
            .ToListAsync();

    private static async Task Execute(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

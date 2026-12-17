using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class CategorisationEngineMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261212193641_SingleCurrency";
    private const string EngineMigration = "20261214055924_CategorisationEngine";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_marks_existing_allocations_manual_records_work_and_down_removes_it()
    {
        var databaseName = $"CategorisationEngine_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var columnsBefore = await ColumnNamesAsync(dbContext);
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                DECLARE @category uniqueidentifier = NEWID(), @account uniqueidentifier = NEWID();
                INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ('owner', 0, 0, 0, 0, 0);
                INSERT INTO CategoryNodes (Id, OwnerUserId, Name, NameKey, Position)
                VALUES (@category, 'owner', 'Gym', 'GYM', 0);
                INSERT INTO Accounts (Id, OwnerUserId, Description, MortgageVersion)
                VALUES (@account, 'owner', 'Everyday', 0);
                INSERT INTO Transactions (Id, AccountId, TransactionDate, Description, Amount, Direction, Sequence, CreatedAtUtc, CategoryNodeId)
                VALUES (NEWID(), @account, '2026-01-01', 'Allocated', 1, 'Outgoing', 1, SYSUTCDATETIME(), @category),
                       (NEWID(), @account, '2026-01-01', 'Unallocated', 1, 'Outgoing', 2, SYSUTCDATETIME(), NULL);
                """);

            await dbContext.Database.MigrateAsync(EngineMigration);

            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE AllocationSource = 'Manual' AND Description = 'Allocated'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE AllocationSource IS NULL AND Description = 'Unallocated'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM CategorisationStates WHERE OwnerUserId = 'owner' AND SignalsRevision = 1 AND LastSignalChangeAtUtc IS NOT NULL"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM CategorisationWorkItems WHERE OwnerUserId = 'owner' AND Kind = 'All'"));
            // A source needs a category, and a stage belongs only to the automatic source.
            foreach (var invalid in new[]
            {
                "UPDATE Transactions SET AllocationSource = 'Manual' WHERE CategoryNodeId IS NULL",
                "UPDATE Transactions SET AllocationSource = 'Other' WHERE CategoryNodeId IS NOT NULL",
                "UPDATE Transactions SET AllocationSource = 'Automatic' WHERE CategoryNodeId IS NOT NULL",
                "UPDATE Transactions SET AutomaticStage = 'Exact' WHERE CategoryNodeId IS NOT NULL",
                "UPDATE Transactions SET AutomaticStage = 'Exact' WHERE CategoryNodeId IS NULL",
            })
            {
                await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlRawAsync(invalid));
            }

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(columnsBefore, await ColumnNamesAsync(dbContext));
            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] LIKE 'Categorisation%'"));
            Assert.Equal(1, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE CategoryNodeId IS NOT NULL"));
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

    private static async Task<List<string>> ColumnNamesAsync(AppDbContext dbContext) =>
        await dbContext.Database.SqlQuery<string>(
            $"SELECT [name] AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID(N'dbo.Transactions') ORDER BY [name]")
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

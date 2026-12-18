using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

[Collection(SqlServerCollection.Name)]
public sealed class CertainMatchConfidenceMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261214092203_CategorisationEngineIndexes";
    private const string ConfidenceMigration = "20261217202854_CertainMatchConfidence";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_backfills_confidence_records_release_work_and_down_keeps_allocations()
    {
        var databaseName = $"CertainMatchConfidence_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                DECLARE @category uniqueidentifier = NEWID(), @account uniqueidentifier = NEWID();
                INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ('owner', 0, 0, 0, 0, 0), ('bystander', 0, 0, 0, 0, 0);
                INSERT INTO CategoryNodes (Id, OwnerUserId, Name, NameKey, Position)
                VALUES (@category, 'owner', 'Gym', 'GYM', 0);
                INSERT INTO Accounts (Id, OwnerUserId, Description, MortgageVersion)
                VALUES (@account, 'owner', 'Everyday', 0);
                INSERT INTO Transactions (Id, AccountId, TransactionDate, Description, Amount, Direction, Sequence, CreatedAtUtc,
                    CategoryNodeId, AllocationSource, AutomaticStage)
                VALUES (NEWID(), @account, '2026-01-01', 'Exact', 1, 'Outgoing', 1, SYSUTCDATETIME(), @category, 'Automatic', 'Exact'),
                       (NEWID(), @account, '2026-01-01', 'Merchant', 1, 'Outgoing', 2, SYSUTCDATETIME(), @category, 'Automatic', 'Merchant'),
                       (NEWID(), @account, '2026-01-01', 'Model', 1, 'Outgoing', 3, SYSUTCDATETIME(), @category, 'Automatic', 'Ml'),
                       (NEWID(), @account, '2026-01-01', 'Manual', 1, 'Outgoing', 4, SYSUTCDATETIME(), @category, 'Manual', NULL),
                       (NEWID(), @account, '2026-01-01', 'Unallocated', 1, 'Outgoing', 5, SYSUTCDATETIME(), NULL, NULL, NULL);
                INSERT INTO CategorisationStates (OwnerUserId, SignalsRevision, MlSignalsRevision, ManualActionsRevision,
                    MlManualActionsRevision, ScoringPending, Stage3FailedAttempts, RunIsOverdue, RunIncludesStage3,
                    ViewRevision, ViewChangesPending)
                VALUES ('owner', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), ('bystander', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                """);

            await dbContext.Database.MigrateAsync(ConfidenceMigration);

            // Steps 1 and 2 are certain by definition; step 3 shows nothing until it is rescored (FR-030).
            Assert.Equal(2, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE AutomaticConfidence = 1.0000 AND AutomaticStage IN ('Exact', 'Merchant')"));
            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE AutomaticConfidence IS NOT NULL AND AutomaticStage = 'Ml'"));
            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE AutomaticConfidence IS NOT NULL AND AllocationSource IS DISTINCT FROM 'Automatic'"));

            // One All item and ScoringPending per states row, and the new columns' defaults.
            Assert.Equal(2, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM CategorisationWorkItems WHERE Kind = 'All' AND OwnerUserId IN ('owner', 'bystander')"));
            Assert.Equal(2, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM CategorisationStates WHERE ScoringPending = 1 AND RunIsRelearn = 0 AND RelearnRevision = 0 AND AgeRuleCheckedOn IS NULL"));

            // A confidence needs an automatic allocation and a value from 0 to 1.
            foreach (var invalid in new[]
            {
                "UPDATE Transactions SET AutomaticConfidence = 0.5 WHERE AllocationSource = 'Manual'",
                "UPDATE Transactions SET AutomaticConfidence = 0.5 WHERE AllocationSource IS NULL",
                "UPDATE Transactions SET AutomaticConfidence = 1.5 WHERE AutomaticStage = 'Ml'",
                "UPDATE Transactions SET AutomaticConfidence = -0.1 WHERE AutomaticStage = 'Ml'",
            })
            {
                await Assert.ThrowsAnyAsync<Exception>(() => dbContext.Database.ExecuteSqlRawAsync(invalid));
            }

            // A relearn has a known state and phase, and at most one row a user.
            await dbContext.Database.ExecuteSqlRawAsync(
                "INSERT INTO CategorisationRelearns (OwnerUserId, RelearnId, State, RequestedAtUtc) VALUES ('owner', NEWID(), 'Waiting', SYSUTCDATETIME())");
            foreach (var invalid in new[]
            {
                "INSERT INTO CategorisationRelearns (OwnerUserId, RelearnId, State, RequestedAtUtc) VALUES ('bystander', NEWID(), 'Unknown', SYSUTCDATETIME())",
                "INSERT INTO CategorisationRelearns (OwnerUserId, RelearnId, State, Phase, RequestedAtUtc) VALUES ('bystander', NEWID(), 'Running', 'Unknown', SYSUTCDATETIME())",
                "INSERT INTO CategorisationRelearns (OwnerUserId, RelearnId, State, RequestedAtUtc) VALUES ('owner', NEWID(), 'Waiting', SYSUTCDATETIME())",
            })
            {
                await Assert.ThrowsAsync<SqlException>(() => dbContext.Database.ExecuteSqlRawAsync(invalid));
            }

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            // Allocations are kept; confidences, relearn history and the age rule date are lost.
            Assert.Equal(4, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM Transactions WHERE CategoryNodeId IS NOT NULL"));
            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'CategorisationRelearns'"));
            Assert.Equal(0, await Count(dbContext,
                "SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [name] IN ('AutomaticConfidence', 'AgeRuleCheckedOn', 'RunIsRelearn', 'RelearnRevision')"));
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

    private static async Task Execute(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

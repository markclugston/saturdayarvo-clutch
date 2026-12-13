using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/072-single-currency/data-model.md "Migration SingleCurrency".
[Collection(SqlServerCollection.Name)]
public sealed class SingleCurrencyMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261211200544_BudgetReviewAllocation";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Dropping_the_currency_keeps_every_row_amount_and_audit_record_and_rolls_back_as_AUD()
    {
        var databaseName = $"SingleCurrency_{Guid.NewGuid():N}";
        var admin = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "master" };
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = databaseName };

        await Execute(admin.ConnectionString, $"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(target.ConnectionString)
                .Options);
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var owner = Guid.NewGuid().ToString("N");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO AspNetUsers (Id, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount) VALUES ({owner}, 0, 0, 0, 0, 0)");
            foreach (var (currency, amount) in new[] { ("AUD", 1234.50m), ("USD", 0.05m), ("JPY", 1500m) })
            {
                var account = Guid.NewGuid();
                var asset = Guid.NewGuid();
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO Accounts (Id, OwnerUserId, Description, CurrencyCode) VALUES ({account}, {owner}, {currency + " account"}, {currency})");
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO Transactions (Id, AccountId, TransactionDate, Description, Amount, Direction, Balance, Sequence, CreatedAtUtc) VALUES ({Guid.NewGuid()}, {account}, {new DateOnly(2026, 1, 5)}, {"Deposit"}, {amount}, {"Incoming"}, {amount}, 1, {DateTimeOffset.UtcNow})");
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO Assets (Id, OwnerUserId, Name, NameKey, CurrencyCode, CreatedAtUtc) VALUES ({asset}, {owner}, {currency}, {currency}, {currency}, {DateTimeOffset.UtcNow})");
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO AssetValuations (Id, AssetId, Value, ValuationDate) VALUES ({Guid.NewGuid()}, {asset}, {amount}, {new DateOnly(2026, 1, 5)})");
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO Audit (Id, ActingUserId, OccurredAtUtc, EventCode, Description) VALUES ({Guid.NewGuid()}, {owner}, {DateTimeOffset.UtcNow}, {"AssetCreate"}, {$"Asset was created. Currency: {currency}."})");
            }

            var rows = await RowsAsync(dbContext);
            var audits = await AuditsAsync(dbContext);

            await dbContext.Database.MigrateAsync();

            Assert.Equal(0, await CurrencyColumnCountAsync(dbContext));
            Assert.Equal(0, await CurrencyCheckCountAsync(dbContext));
            Assert.Equal(rows, await RowsAsync(dbContext));
            Assert.Equal(audits, await AuditsAsync(dbContext));

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(2, await CurrencyColumnCountAsync(dbContext));
            Assert.Equal(2, await CurrencyCheckCountAsync(dbContext));
            Assert.Equal(6, await ScalarAsync<int>(
                dbContext,
                $"SELECT COUNT(*) AS [Value] FROM (SELECT CurrencyCode FROM Accounts UNION ALL SELECT CurrencyCode FROM Assets) codes WHERE CurrencyCode = 'AUD'"));
            Assert.Equal(rows, await RowsAsync(dbContext));
            Assert.Equal(audits, await AuditsAsync(dbContext));
        }
        finally
        {
            await Execute(
                admin.ConnectionString,
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    // Every account and asset with its amounts, one line each.
    private static Task<List<string>> RowsAsync(AppDbContext dbContext) =>
        dbContext.Database.SqlQuery<string>(
            $"""
            SELECT CONCAT(a.Id, '|', a.Description, '|', t.Amount, '|', t.Balance) AS [Value]
            FROM Accounts a JOIN Transactions t ON t.AccountId = a.Id
            UNION ALL
            SELECT CONCAT(a.Id, '|', a.Name, '|', v.Value, '|', v.ValuationDate)
            FROM Assets a JOIN AssetValuations v ON v.AssetId = a.Id
            ORDER BY [Value]
            """).ToListAsync();

    private static Task<List<string>> AuditsAsync(AppDbContext dbContext) =>
        dbContext.Database.SqlQuery<string>(
            $"SELECT CONCAT(Id, '|', ActingUserId, '|', CONVERT(nvarchar(40), OccurredAtUtc, 127), '|', EventCode, '|', Description) AS [Value] FROM Audit ORDER BY [Value]")
            .ToListAsync();

    private static Task<int> CurrencyColumnCountAsync(AppDbContext dbContext) =>
        ScalarAsync<int>(
            dbContext,
            $"SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [name] = 'CurrencyCode' AND [object_id] IN (OBJECT_ID(N'dbo.Accounts'), OBJECT_ID(N'dbo.Assets'))");

    private static Task<int> CurrencyCheckCountAsync(AppDbContext dbContext) =>
        ScalarAsync<int>(
            dbContext,
            $"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] IN ('CK_Accounts_SupportedCurrency', 'CK_Assets_SupportedCurrency')");

    private static Task<T> ScalarAsync<T>(AppDbContext dbContext, FormattableString sql) =>
        dbContext.Database.SqlQuery<T>(sql).SingleAsync();

    private static async Task Execute(string connectionString, string commandText)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/040-close-open-gaps/data-model.md "Migration NameKeys".
[Collection(SqlServerCollection.Name)]
public sealed class NameKeysMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261130091233_CategoryNameKey";
    private const string NameKeysMigration = "20261130095746_NameKeys";

    private static readonly string[] ExistingNames = ["Home", "Café", "Cafe", "ı", "i", "ſ", "Food 🍕x"];

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Upgrade_keys_every_existing_name_and_the_system_configuration()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var owner = await AddOwnerAsync(dbContext);
            var mortgages = new List<string>();
            var configurations = new List<string>();
            foreach (var name in ExistingNames)
            {
                // Only those the old indexes accept beside the earlier ones.
                if (await TryInsertAsync(() => InsertMortgageAsync(dbContext, owner, name)))
                {
                    mortgages.Add(name);
                }

                if (await TryInsertAsync(() => InsertConfigurationAsync(dbContext, owner, name)))
                {
                    configurations.Add(name);
                }
            }

            Assert.Contains("ı", mortgages);
            // Later migrations replace the mortgage table, so read it where this migration leaves it.
            await dbContext.Database.MigrateAsync(NameKeysMigration);
            dbContext.ChangeTracker.Clear();

            var storedMortgages = await dbContext.Database
                .SqlQuery<StoredName>($"SELECT [Name], [NameKey] FROM [Mortgages]")
                .ToListAsync();
            Assert.Equal(
                mortgages.Order(StringComparer.Ordinal),
                storedMortgages.Select(item => item.Name).Order(StringComparer.Ordinal));
            Assert.All(storedMortgages, item => Assert.Equal(NameKey.For(item.Name), item.NameKey));
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();
            var stored = await dbContext.CsvFileConfigurations.AsNoTracking().ToListAsync();
            Assert.Equal(
                configurations.Append("Bankwest").Append("Macquarie Bank").Order(StringComparer.Ordinal),
                stored.Select(item => item.Name).Order(StringComparer.Ordinal));
            Assert.All(stored, item => Assert.Equal(NameKey.For(item.Name), item.NameKey));
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Storage_refuses_one_owner_two_names_with_one_key()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(NameKeysMigration);
            var owner = await AddOwnerAsync(dbContext);
            await InsertKeyedMortgageAsync(dbContext, owner, "Home");
            await Assert.ThrowsAsync<SqlException>(() => InsertKeyedMortgageAsync(dbContext, owner, "HOME"));
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();

            dbContext.CsvFileConfigurations.AddRange(
                NewConfiguration(owner, "Bank"), NewConfiguration(owner, "BANK"));

            await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rollback_restores_the_name_indexes_and_keeps_every_row()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
            var owner = await AddOwnerAsync(dbContext);
            dbContext.CsvFileConfigurations.Add(NewConfiguration(owner, "Bank"));
            await dbContext.SaveChangesAsync();

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(
                ["IX_CsvFileConfigurations_OwnerUserId_Name", "IX_Mortgages_OwnerUserId_Name"],
                await NameIndexesAsync(dbContext));
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();
            Assert.Equal(3, await dbContext.CsvFileConfigurations.CountAsync());
        });
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rollback_changes_nothing_while_names_only_the_new_rule_allows_exist(bool mortgage)
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
            // Later migrations roll back on their own, so start from the migration under test.
            await dbContext.Database.MigrateAsync(NameKeysMigration);
            var pending = await dbContext.Database.GetPendingMigrationsAsync();
            var owner = await AddOwnerAsync(dbContext);
            if (mortgage)
            {
                await InsertKeyedMortgageAsync(dbContext, owner, "Strasse");
                await InsertKeyedMortgageAsync(dbContext, owner, "Straße");
            }
            else
            {
                dbContext.CsvFileConfigurations.AddRange(
                    NewConfiguration(owner, "Strasse"), NewConfiguration(owner, "Straße"));
                await dbContext.SaveChangesAsync();
            }

            await Assert.ThrowsAsync<SqlException>(
                () => dbContext.Database.MigrateAsync(PrecedingMigration));

            Assert.Equal(
                ["IX_CsvFileConfigurations_OwnerUserId_NameKey", "IX_Mortgages_OwnerUserId_NameKey"],
                await NameIndexesAsync(dbContext));
            Assert.Equal(pending, await dbContext.Database.GetPendingMigrationsAsync());
        });
    }

    private static CsvFileConfiguration NewConfiguration(string owner, string name) =>
        CsvFileConfiguration.CreateUserConfiguration(owner, name, 1, "{}", DateTimeOffset.UtcNow);

    private static async Task<bool> TryInsertAsync(Func<Task> insert)
    {
        try
        {
            await insert();
            return true;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return false;
        }
    }

    private static Task InsertMortgageAsync(AppDbContext dbContext, string owner, string name) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Mortgages (Id, OwnerUserId, Name, OpeningBalance, Duration, DisbursalDate, PaymentFrequency, CreatedAtUtc, Version) VALUES ({Guid.NewGuid()}, {owner}, {name}, {1000m}, {12}, {new DateOnly(2025, 1, 1)}, {"Monthly"}, {DateTimeOffset.UtcNow}, {1})");

    private sealed record StoredName(string Name, string NameKey);

    private static Task InsertKeyedMortgageAsync(AppDbContext dbContext, string owner, string name) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Mortgages (Id, OwnerUserId, Name, NameKey, OpeningBalance, Duration, DisbursalDate, PaymentFrequency, CreatedAtUtc, Version) VALUES ({Guid.NewGuid()}, {owner}, {name}, {NameKey.For(name)}, {1000m}, {12}, {new DateOnly(2025, 1, 1)}, {"Monthly"}, {DateTimeOffset.UtcNow}, {1})");

    private static Task InsertConfigurationAsync(AppDbContext dbContext, string owner, string name) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO CsvFileConfigurations (Id, OwnerUserId, Name, SchemaVersion, MappingJson, CreatedAtUtc) VALUES ({Guid.NewGuid()}, {owner}, {name}, {1}, {"{}"}, {DateTimeOffset.UtcNow})");

    private static Task<List<string>> NameIndexesAsync(AppDbContext dbContext) =>
        dbContext.Database
            .SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] IN (OBJECT_ID(N'dbo.Mortgages'), OBJECT_ID(N'dbo.CsvFileConfigurations')) AND [name] LIKE '%[_]Name%' ORDER BY [name]")
            .ToListAsync();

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
        return id;
    }

    private async Task WithDatabaseAsync(Func<AppDbContext, Task> action)
    {
        var databaseName = $"NameKeys_{Guid.NewGuid():N}";
        var target = new SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            InitialCatalog = databaseName,
        };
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

using System.Net;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Mortgages;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Persistence;

// specs/040-close-open-gaps/data-model.md "Migration NameKeys".
[Collection(SqlServerCollection.Name)]
public sealed class NameKeysMigrationTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261130091233_CategoryNameKey";
    private const string NameKeysMigration = "20261130095746_NameKeys";

    private static readonly string[] ExistingNames = ["Home", "Café", "Cafe", "ı", "i", "ſ", "Food 🍕x"];

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("Strasse", "Straße")]
    [InlineData("Home 🏠", "Home 🏡")]
    public async Task Mortgage_names_differing_by_more_than_letter_case_are_both_saved(
        string first,
        string second)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAsync(client, Body(first));

        await CreateAsync(client, Body(second));

        Assert.Equal([first, second], (await ListAsync(client)).Select(mortgage => mortgage.Name));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("Straße", " STRAßE ")]
    [InlineData("Home", "HOME")]
    public async Task Mortgage_names_differing_only_by_letter_case_are_refused_on_the_name(
        string first,
        string second)
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        await CreateAsync(client, Body(first));

        using var response = await SendAsync(client, HttpMethod.Post, "/api/mortgages", Body(second));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(["A mortgage with this name already exists"], problem.Errors!["name"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_mortgage_can_change_the_case_of_its_own_name()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var mortgage = await CreateAsync(client, Body("Home"));

        using var response = await SendAsync(
            client, HttpMethod.Put, $"/api/mortgages/{mortgage.Id}", Body("HOME", version: mortgage.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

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
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();

            var storedMortgages = await dbContext.Mortgages.AsNoTracking().ToListAsync();
            Assert.Equal(
                mortgages.Order(StringComparer.Ordinal),
                storedMortgages.Select(item => item.Name).Order(StringComparer.Ordinal));
            Assert.All(storedMortgages, item => Assert.Equal(NameKey.For(item.Name), item.NameKey));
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
            await dbContext.Database.MigrateAsync();
            var owner = await AddOwnerAsync(dbContext);
            dbContext.Mortgages.AddRange(NewMortgage(owner, "Home"), NewMortgage(owner, "HOME"));
            await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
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
            dbContext.Mortgages.Add(NewMortgage(owner, "Home"));
            dbContext.CsvFileConfigurations.Add(NewConfiguration(owner, "Bank"));
            await dbContext.SaveChangesAsync();

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(
                ["IX_CsvFileConfigurations_OwnerUserId_Name", "IX_Mortgages_OwnerUserId_Name"],
                await NameIndexesAsync(dbContext));
            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();
            Assert.Equal("HOME", (await dbContext.Mortgages.AsNoTracking().SingleAsync()).NameKey);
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
                dbContext.Mortgages.AddRange(NewMortgage(owner, "Strasse"), NewMortgage(owner, "Straße"));
            }
            else
            {
                dbContext.CsvFileConfigurations.AddRange(
                    NewConfiguration(owner, "Strasse"), NewConfiguration(owner, "Straße"));
            }

            await dbContext.SaveChangesAsync();

            await Assert.ThrowsAsync<SqlException>(
                () => dbContext.Database.MigrateAsync(PrecedingMigration));

            Assert.Equal(
                ["IX_CsvFileConfigurations_OwnerUserId_NameKey", "IX_Mortgages_OwnerUserId_NameKey"],
                await NameIndexesAsync(dbContext));
            Assert.Equal(pending, await dbContext.Database.GetPendingMigrationsAsync());
        });
    }

    private static Mortgage NewMortgage(string owner, string name) =>
        Mortgage.Create(
            owner, name, 1000m, 12, new DateOnly(2025, 1, 1), PaymentFrequency.Monthly, [], null,
            DateTimeOffset.UtcNow);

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

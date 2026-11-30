using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Categories;
using Clutch.API.Domain.Shared;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Persistence.Migrations;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categories;

// specs/039-close-remaining-gaps/data-model.md "CategoryNode".
[Collection(SqlServerCollection.Name)]
public sealed class CategoryNameKeyTests(SqlServerFixture fixture)
{
    private const string PrecedingMigration = "20261129002457_EditableCsvFileConfigurations";
    private const string Path = "/api/category-nodes";

    // Names the preceding schema allows side by side, including ones SQL Server cases differently.
    private static readonly string[] ExistingNames =
        ["Groceries", "Café", "Cafe", "Σίγμα", "i", "ı", "ſ", "s", "Straße 2", "Ǆ-label", "ⓐ", "Ａ1", "Food 🍕"];

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("Strasse", "Straße")]
    [InlineData("Food 🍕", "Food 🍔")]
    [InlineData("Café", "Café")]
    [InlineData("A", "Ａ")]
    [InlineData("あ", "ア")]
    [InlineData("ab", "a‍b")]
    [InlineData("I", "ı")]
    public async Task Names_differing_by_more_than_letter_case_are_both_saved(string first, string second)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        await CreateAsync(client, first, HttpStatusCode.Created);

        await CreateAsync(client, second, HttpStatusCode.Created);

        var tree = await client.GetFromJsonAsync<List<Node>>(Path);
        Assert.Equal([first, second], tree!.Select(node => node.Name));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("Groceries", "GROCERIES")]
    [InlineData("Straße", "STRAßE")]
    [InlineData("Food 🍕", "food 🍕")]
    public async Task Names_differing_only_by_letter_case_are_refused_on_the_name(string first, string second)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        await CreateAsync(client, first, HttpStatusCode.Created);

        using var response = await CreateAsync(client, second, HttpStatusCode.Conflict);

        var problem = await Shared.ProblemAsync(response);
        Assert.Equal("name", Assert.Single(problem.Errors!).Key);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Storage_refuses_siblings_with_one_key_even_without_the_service_check()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
            var owner = await AddOwnerAsync(dbContext);
            Assert.True(CategoryNode.TryCreate(owner, null, "Food", 0, out var first));
            Assert.True(CategoryNode.TryCreate(owner, null, "FOOD", 1, out var second));

            dbContext.CategoryNodes.AddRange(first!, second!);

            await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Upgrade_keeps_every_category_and_gives_it_the_key_the_domain_would()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);
            var owner = await AddOwnerAsync(dbContext);
            var parent = Guid.NewGuid();
            await InsertAsync(dbContext, parent, owner, null, "Parent", 0);
            // "i" and "ı" are distinct to both the old collation and the new key.
            var names = await InsertDistinctAsync(dbContext, owner, parent);

            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();

            var children = await dbContext.CategoryNodes.AsNoTracking()
                .Where(node => node.ParentId == parent)
                .OrderBy(node => node.Position)
                .ToListAsync();
            Assert.Equal(names, children.Select(node => node.Name));
            Assert.All(children, node => Assert.Equal(NameKey.For(node.Name), node.NameKey));
        });
    }

    // Every character of the basic plane: no two names the service tells apart may share a
    // backfilled key, or the upgrade could not build its index.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Backfill_never_gives_one_key_to_names_that_differ()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync(PrecedingMigration);
#pragma warning disable EF1002 // The expression is the migration's own constant.
            var keys = await dbContext.Database.SqlQueryRaw<BackfillRow>(
                $"""
                WITH [Codes] AS (
                    SELECT TOP (65535) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS int) AS [Code]
                    FROM sys.all_objects AS [a] CROSS JOIN sys.all_objects AS [b]),
                [Names] AS (
                    SELECT [Code], CAST(NCHAR([Code]) AS nvarchar(100)) AS [Name]
                    FROM [Codes] WHERE [Code] NOT BETWEEN 55296 AND 57343)
                SELECT [Code], {CategoryNameKey.BackfilledKey} AS [Key] FROM [Names]
                """).ToListAsync();
#pragma warning restore EF1002

            Assert.Equal(65535 - 2048, keys.Count);
            var shared = keys
                .GroupBy(row => row.Key, StringComparer.Ordinal)
                .Where(group => group
                    .Select(row => NameKey.For(char.ConvertFromUtf32(row.Code)))
                    .Distinct(StringComparer.Ordinal)
                    .Count() > 1)
                .Select(group => string.Join(" ", group.Select(row => $"U+{row.Code:X4}")));
            Assert.Empty(shared);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rollback_restores_the_name_index_and_keeps_every_category()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
            var owner = await AddOwnerAsync(dbContext);
            Assert.True(CategoryNode.TryCreate(owner, null, "Food", 0, out var node));
            dbContext.CategoryNodes.Add(node!);
            await dbContext.SaveChangesAsync();

            await dbContext.Database.MigrateAsync(PrecedingMigration);

            Assert.Equal(
                ["IX_CategoryNodes_OwnerUserId_ParentId_Name"],
                await NameIndexesAsync(dbContext));
            await Assert.ThrowsAsync<SqlException>(
                () => InsertAsync(dbContext, Guid.NewGuid(), owner, null, "FOOD", 1));

            await dbContext.Database.MigrateAsync();
            dbContext.ChangeTracker.Clear();
            Assert.Equal("FOOD", (await dbContext.CategoryNodes.AsNoTracking().SingleAsync()).NameKey);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rollback_changes_nothing_while_siblings_only_the_new_rule_allows_exist()
    {
        await WithDatabaseAsync(async dbContext =>
        {
            await dbContext.Database.MigrateAsync();
            var owner = await AddOwnerAsync(dbContext);
            Assert.True(CategoryNode.TryCreate(owner, null, "Strasse", 0, out var first));
            Assert.True(CategoryNode.TryCreate(owner, null, "Straße", 1, out var second));
            dbContext.CategoryNodes.AddRange(first!, second!);
            await dbContext.SaveChangesAsync();

            await Assert.ThrowsAsync<SqlException>(
                () => dbContext.Database.MigrateAsync(PrecedingMigration));

            Assert.Equal(
                ["IX_CategoryNodes_OwnerUserId_ParentId_NameKey"],
                await NameIndexesAsync(dbContext));
            dbContext.ChangeTracker.Clear();
            Assert.Equal(2, await dbContext.CategoryNodes.CountAsync());
            // Later migrations roll back first, each on its own; this one stays applied.
            Assert.DoesNotContain(
                await dbContext.Database.GetPendingMigrationsAsync(),
                migration => migration.EndsWith("_CategoryNameKey", StringComparison.Ordinal));
        });
    }

    // Each of the existing names the old index accepts as a sibling of those before it.
    private static async Task<List<string>> InsertDistinctAsync(AppDbContext dbContext, string owner, Guid parent)
    {
        var inserted = new List<string>();
        foreach (var name in ExistingNames)
        {
            try
            {
                await InsertAsync(dbContext, Guid.NewGuid(), owner, parent, name, inserted.Count);
                inserted.Add(name);
            }
            catch (SqlException exception) when (exception.Number is 2601 or 2627)
            {
            }
        }

        Assert.Contains("ı", inserted);
        Assert.Contains("Café", inserted);
        return inserted;
    }

    private static Task<List<string>> NameIndexesAsync(AppDbContext dbContext) =>
        dbContext.Database
            .SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'dbo.CategoryNodes') AND [name] LIKE '%Name%'")
            .ToListAsync();

    private static Task InsertAsync(
        AppDbContext dbContext,
        Guid id,
        string owner,
        Guid? parent,
        string name,
        int position) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO CategoryNodes (Id, OwnerUserId, ParentId, Name, Position) VALUES ({id}, {owner}, {parent}, {name}, {position})");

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

    private static async Task<HttpResponseMessage> CreateAsync(HttpClient client, string name, HttpStatusCode expected)
    {
        var response = await Shared.SendAsync(client, HttpMethod.Post, Path, new { name, parentId = (Guid?)null });
        Assert.Equal(expected, response.StatusCode);
        return response;
    }

    private async Task WithDatabaseAsync(Func<AppDbContext, Task> action)
    {
        var databaseName = $"CategoryNameKey_{Guid.NewGuid():N}";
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

    private sealed record Node(Guid Id, Guid? ParentId, string Name, int Depth);

    private sealed record BackfillRow(int Code, string Key);
}

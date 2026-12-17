using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Budget;
using Clutch.API.Application.Categories;
using Clutch.API.Application.Categorisation;
using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

/// <summary>Only a category deleted during a save reads as not found; any other save failure is a server error.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class SaveFailureTests(SqlServerFixture fixture)
{
    private const string Trigger = "TR_Test_FailBudgetAudit";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_allocation_save_is_a_server_error_and_moves_nothing()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var marker = $"Failing {Guid.NewGuid():N}";
        var id = await SeedAsync(fixture, account, new DateOnly(2026, 11, 14), 5m, marker);

        await FailAuditsContainingAsync(marker);
        try
        {
            using var response = await AllocateAsync(client, new[] { id }, food.Id);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Null(await AllocationOfAsync(fixture, id));
        }
        finally
        {
            await DropTriggerAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_budget_save_is_a_server_error()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var marker = $"Failing {Guid.NewGuid():N}";
        var category = await CreateNodeAsync(client, marker);

        await FailAuditsContainingAsync(marker);
        try
        {
            using var response = await SendAsync(
                client, HttpMethod.Put, $"/api/budget-review/budgets/{category.Id}", new { amount = "10" });

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            await DropTriggerAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_destination_deleted_during_the_save_is_not_found()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var account = await CreateAccountAsync(client, "Everyday");
        var id = await SeedAsync(fixture, account, new DateOnly(2026, 11, 14), 5m);
        var owner = await OwnerOfAsync(food.Id);

        await using var db = CreateDbContext(new DeleteCategoryBeforeSave(fixture.ConnectionString, food.Id));
        var service = new AllocationService(
            db, new CategoryNodeService(db, new CategorisationWork(db, TimeProvider.System), new CategorisationSignal()),
            new CategorisationWork(db, TimeProvider.System), new CategorisationSignal(), TimeProvider.System, NullLogger<AllocationService>.Instance);

        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => service.AllocateAsync(owner, [id], food.Id, CancellationToken.None));

        Assert.Equal(404, problem.StatusCode);
        Assert.Null(await AllocationOfAsync(fixture, id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_category_deleted_during_a_budget_save_is_not_found()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        var owner = await OwnerOfAsync(food.Id);

        await using var db = CreateDbContext(new DeleteCategoryBeforeSave(fixture.ConnectionString, food.Id));
        var service = new CategoryBudgetService(
            db, new CategoryNodeService(db, new CategorisationWork(db, TimeProvider.System), new CategorisationSignal()), TimeProvider.System, NullLogger<CategoryBudgetService>.Instance);

        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => service.SetAsync(owner, food.Id, "10", CancellationToken.None));

        Assert.Equal(404, problem.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_category_deleted_while_its_budget_changes_is_not_found()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var food = await CreateNodeAsync(client, "Food");
        using var set = await SendAsync(
            client, HttpMethod.Put, $"/api/budget-review/budgets/{food.Id}", new { amount = "5" });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var owner = await OwnerOfAsync(food.Id);

        await using var db = CreateDbContext(new DeleteCategoryBeforeSave(fixture.ConnectionString, food.Id));
        var service = new CategoryBudgetService(
            db, new CategoryNodeService(db, new CategorisationWork(db, TimeProvider.System), new CategorisationSignal()), TimeProvider.System, NullLogger<CategoryBudgetService>.Instance);

        var problem = await Assert.ThrowsAsync<ApiProblemException>(
            () => service.SetAsync(owner, food.Id, "10", CancellationToken.None));

        Assert.Equal(404, problem.StatusCode);
    }

    private AppDbContext CreateDbContext(IInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(fixture.ConnectionString)
            .AddInterceptors(interceptor)
            .Options);

    private async Task<string> OwnerOfAsync(Guid categoryId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CategoryNodes.Where(node => node.Id == categoryId).Select(node => node.OwnerUserId).SingleAsync();
    }

    private Task FailAuditsContainingAsync(string marker) =>
        ExecuteAsync(
            $"CREATE TRIGGER {Trigger} ON Audit AFTER INSERT AS "
            + $"IF EXISTS (SELECT 1 FROM inserted WHERE [Description] LIKE '%{marker}%') "
            + "THROW 51071, 'Injected audit failure.', 1;");

    private Task DropTriggerAsync() => ExecuteAsync($"DROP TRIGGER IF EXISTS {Trigger}");

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class DeleteCategoryBeforeSave(string connectionString, Guid categoryId) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand("DELETE FROM [CategoryNodes] WHERE [Id] = @id", connection);
            command.Parameters.AddWithValue("@id", categoryId);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return result;
        }
    }
}

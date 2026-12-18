using System.Net;
using Clutch.API.Application.Categorisation;
using Clutch.API.Domain.Categorisation;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Budget.BudgetTestSupport;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

/// <summary>A signed-in user with one account. The engine runs only when a test runs it.</summary>
internal sealed class EngineUser(
    WebApplicationFactory<Program> factory,
    HttpClient client,
    Guid accountId,
    string userId,
    object credentials) : IDisposable
{
    private static int _day;
    private static int _sequence;

    public WebApplicationFactory<Program> Factory { get; } = factory;

    public HttpClient Client { get; } = client;

    public Guid AccountId { get; } = accountId;

    public string UserId { get; } = userId;

    public CategorisationRunner Runner => Factory.Services.GetRequiredService<CategorisationRunner>();

    public static Task<EngineUser> CreateAsync(SqlServerFixture fixture) => CreateAsync(fixture.Factory);

    public static async Task<EngineUser> CreateAsync(WebApplicationFactory<Program> factory)
    {
        var credentials = new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            password = "Test-only!Password-123",
        };
        var client = CreateClient(factory);
        using var register = await SendAsync(client, HttpMethod.Post, "/api/security/register", credentials);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        await SignInAsync(client, credentials);
        var account = await CreateAccountAsync(client, "Everyday");
        var userId = await QueryAsync(factory, db => db.Accounts
            .Where(item => item.Id == account)
            .Select(item => item.OwnerUserId!)
            .SingleAsync());
        return new EngineUser(factory, client, account, userId, credentials);
    }

    /// <summary>The same user signed in on another instance.</summary>
    public async Task<HttpClient> SignInElsewhereAsync(WebApplicationFactory<Program> other)
    {
        var client = CreateClient(other);
        await SignInAsync(client, credentials);
        return client;
    }

    private static async Task SignInAsync(HttpClient client, object credentials)
    {
        using var login = await SendAsync(client, HttpMethod.Post, "/api/security/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
    }

    private static async Task<T> QueryAsync<T>(
        WebApplicationFactory<Program> factory,
        Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query) => QueryAsync(Factory, query);

    public async Task<Guid> CategoryAsync(string name, Guid? parentId = null) =>
        (await CreateNodeAsync(Client, name, parentId)).Id;

    // Seeded straight into the database, so it records no engine work.
    public Task<Guid> SeedRowAsync(
        string description,
        Guid? category = null,
        TransactionDirection direction = TransactionDirection.Outgoing,
        decimal amount = 10m,
        Guid? accountId = null,
        DateOnly? date = null) =>
        QueryAsync(async db =>
        {
            Assert.True(Transaction.TryCreate(
                accountId ?? AccountId,
                date ?? new DateOnly(2026, 1, 1).AddDays(Interlocked.Increment(ref _day) % 300),
                description,
                amount,
                direction,
                null,
                Interlocked.Increment(ref _sequence) + 100_000,
                DateTimeOffset.UtcNow,
                out var row));
            row!.AllocateManually(category, DateTimeOffset.UtcNow);
            db.Transactions.Add(row);
            await db.SaveChangesAsync();
            return row.Id;
        });

    /// <summary>The user's manual allocation through the API.</summary>
    public async Task AllocateRowsAsync(Guid? category, params Guid[] ids)
    {
        using var response = await AllocateAsync(Client, ids, category);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public Task<RunResult?> RunAsync(bool fromSignal = true) =>
        Runner.RunAsync(UserId, "manual", fromSignal, CancellationToken.None);

    /// <summary>Runs what is due now; stage 3 waits for its quiet period.</summary>
    public async Task DrainAsync()
    {
        for (var index = 0; index < 20; index++)
        {
            if (await RunAsync(fromSignal: false) is null)
            {
                return;
            }
        }

        Assert.Fail("The engine did not come to rest.");
    }

    /// <summary>Lets the quiet period pass, then runs everything.</summary>
    public async Task SettleAsync()
    {
        await QuietAsync();
        await DrainAsync();
    }

    public Task<int> QuietAsync()
    {
        DateTimeOffset? earlier = DateTimeOffset.UtcNow.AddMinutes(-1);
        return QueryAsync(db => db.CategorisationStates
            .Where(state => state.OwnerUserId == UserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(state => state.LastSignalChangeAtUtc, earlier)
                .SetProperty(state => state.Stage3RetryNotBeforeUtc, (DateTimeOffset?)null)));
    }

    public Task<Transaction> RowAsync(Guid id) =>
        QueryAsync(db => db.Transactions.AsNoTracking().SingleAsync(row => row.Id == id));

    public async Task AssertAutomaticAsync(Guid id, Guid category, AutomaticStage stage)
    {
        var row = await RowAsync(id);
        Assert.Equal(category, row.CategoryNodeId);
        Assert.Equal(AllocationSource.Automatic, row.AllocationSource);
        Assert.Equal(stage, row.AutomaticStage);
    }

    public async Task AssertUnallocatedAsync(params Guid[] ids)
    {
        foreach (var id in ids)
        {
            var row = await RowAsync(id);
            Assert.Null(row.CategoryNodeId);
            Assert.Null(row.AllocationSource);
            Assert.Null(row.AutomaticStage);
        }
    }

    public Task<CategorisationState> StateAsync() =>
        QueryAsync(db => db.CategorisationStates.AsNoTracking().SingleAsync(state => state.OwnerUserId == UserId));

    public Task<List<CategorisationWorkItem>> WorkItemsAsync() =>
        QueryAsync(db => db.CategorisationWorkItems.AsNoTracking()
            .Where(item => item.OwnerUserId == UserId)
            .OrderBy(item => item.Id)
            .ToListAsync());

    public Task<List<string>> AuditsAsync(string eventCode) =>
        QueryAsync(db => db.Audits
            .Where(audit => audit.EventCode == eventCode && audit.ActingUserId == UserId)
            .OrderBy(audit => audit.OccurredAtUtc)
            .Select(audit => audit.Description)
            .ToListAsync());

    public void Dispose()
    {
        // Relearns start oldest first across users, so one left waiting here would hold up later tests.
        using (var scope = Factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<AppDbContext>().CategorisationRelearns
                .Where(relearn => relearn.OwnerUserId == UserId && relearn.State == RelearnState.Waiting)
                .ExecuteDelete();
        }

        Client.Dispose();
    }
}

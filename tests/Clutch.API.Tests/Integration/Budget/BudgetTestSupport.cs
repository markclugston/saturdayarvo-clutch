using System.Net;
using System.Net.Http.Json;
using Clutch.API.Domain.Shared;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

internal static class BudgetTestSupport
{
    public sealed record NodeDto(Guid Id, Guid? ParentId, string Name, int Depth);

    public sealed record UnallocatedDto(string Total, int Count);

    public sealed record CategoryDto(
        Guid Id,
        Guid? ParentId,
        string Name,
        int Depth,
        string OwnTotal,
        int OwnCount,
        string Total,
        int Count,
        string? Budget);

    public sealed record SummaryDto(string Month, UnallocatedDto Unallocated, List<CategoryDto> Categories);

    public sealed record TransactionDto(
        Guid Id,
        string TransactionDate,
        string Description,
        string Amount,
        string AccountDescription,
        Guid? CategoryId,
        string? Allocation = null,
        int? ConfidencePercent = null,
        List<NoteDto>? Notes = null,
        List<string>? NoteCoverages = null);

    public sealed record NoteDto(Guid Id, string Coverage, string Text, int Version);

    public sealed record TransactionsDto(List<TransactionDto> Items);

    public sealed record ChangedDto(int Changed, int Unchanged);

    public sealed record BudgetDto(Guid CategoryId, string Amount);

    public static string Fixed(string value) =>
        decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)
            .ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static async Task<NodeDto> CreateNodeAsync(HttpClient client, string name, Guid? parentId = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/category-nodes", new { name, parentId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<NodeDto>())!;
    }

    public static async Task<Guid> SeedAsync(
        SqlServerFixture fixture,
        Guid accountId,
        DateOnly date,
        decimal amount,
        string description = "Seeded",
        TransactionDirection direction = TransactionDirection.Outgoing,
        Guid? categoryId = null)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sequence = (await db.Transactions
            .Where(existing => existing.AccountId == accountId && existing.TransactionDate == date)
            .MaxAsync(existing => (int?)existing.Sequence) ?? 0) + 1;
        Assert.True(Transaction.TryCreate(
            accountId, date, description, amount, direction, null, sequence, DateTimeOffset.UtcNow, out var transaction));
        transaction!.AllocateManually(categoryId, DateTimeOffset.UtcNow);
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();
        return transaction.Id;
    }

    public static Task<HttpResponseMessage> PostNoteAsync(
        HttpClient client, object? transactionId, object? coverage, object? text) =>
        SendAsync(client, HttpMethod.Post, "/api/budget-review/notes", new { transactionId, coverage, text });

    public static Task<HttpResponseMessage> PutNoteAsync(HttpClient client, Guid noteId, object? text, object? version) =>
        SendAsync(client, HttpMethod.Put, $"/api/budget-review/notes/{noteId}", new { text, version });

    public static async Task<NoteDto> AddNoteAsync(HttpClient client, Guid transactionId, string coverage, string text)
    {
        using var response = await PostNoteAsync(client, transactionId, coverage, text);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<NoteDto>())!;
    }

    // Keys no description produces (empty, or none yet) are written straight into the row.
    public static async Task SetKeysAsync(
        SqlServerFixture fixture, Guid transactionId, string? descriptionKey, string? merchantKey)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Transactions.Where(row => row.Id == transactionId).ExecuteUpdateAsync(setters => setters
            .SetProperty(row => row.DescriptionKey, descriptionKey)
            .SetProperty(row => row.MerchantKey, merchantKey));
    }

    public static async Task<SummaryDto> SummaryAsync(HttpClient client, string month)
    {
        using var response = await client.GetAsync($"/api/budget-review?month={month}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SummaryDto>())!;
    }

    public static async Task<List<TransactionDto>> TransactionsAsync(HttpClient client, string month, string category)
    {
        using var response = await client.GetAsync($"/api/budget-review/transactions?month={month}&category={category}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TransactionsDto>())!.Items;
    }

    public static async Task<HttpResponseMessage> AllocateAsync(HttpClient client, object transactionIds, Guid? categoryId) =>
        await SendAsync(client, HttpMethod.Put, "/api/budget-review/allocations", new { transactionIds, categoryId });

    public static async Task<List<string>> AuditDescriptionsAsync(SqlServerFixture fixture, string eventCode)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Audits
            .Where(audit => audit.EventCode == eventCode)
            .OrderBy(audit => audit.OccurredAtUtc)
            .Select(audit => audit.Description)
            .ToListAsync();
    }

    public static async Task<Guid?> AllocationOfAsync(SqlServerFixture fixture, Guid transactionId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Transactions
            .Where(transaction => transaction.Id == transactionId)
            .Select(transaction => transaction.CategoryNodeId)
            .SingleAsync();
    }
}

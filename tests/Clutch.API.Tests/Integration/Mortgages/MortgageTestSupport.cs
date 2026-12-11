using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Mortgages;

internal static class MortgageTestSupport
{
    public sealed record RateChange(decimal NewInterestRate, string EffectiveDate);

    public sealed record MortgageDto(
        Guid AccountId,
        decimal? OpeningBalance,
        int? Duration,
        string? DisbursalDate,
        string? PaymentFrequency,
        List<RateChange> InterestRateChanges,
        int Version,
        string? AccountName = null);

    public sealed record ProblemDto(
        string? Type,
        string? Title,
        int? Status,
        Dictionary<string, string[]>? Errors);

    private sealed record CsrfTokenResponse(string RequestToken);

    public static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

    public static async Task<HttpClient> SignedInClientAsync(WebApplicationFactory<Program> factory)
    {
        var client = CreateClient(factory);
        var credentials = new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            password = "Test-only!Password-123",
        };
        using var register = await SendAsync(client, HttpMethod.Post, "/api/security/register", credentials);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await SendAsync(client, HttpMethod.Post, "/api/security/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        return client;
    }

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? content,
        bool withCsrf = true)
    {
        using var request = new HttpRequestMessage(method, path);
        if (content is not null)
        {
            request.Content = JsonContent.Create(content);
        }

        if (withCsrf)
        {
            using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
            tokenResponse.EnsureSuccessStatusCode();
            var token = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
            request.Headers.Add("X-CSRF-TOKEN", token!.RequestToken);
        }

        return await client.SendAsync(request);
    }

    public static object Body(
        object? openingBalance = null,
        object? duration = null,
        string? disbursalDate = "2000-01-01",
        string? paymentFrequency = "Monthly",
        object? rates = null,
        int? version = null) =>
        new Dictionary<string, object?>
        {
            ["openingBalance"] = openingBalance ?? 250000.5m,
            ["duration"] = duration ?? 360,
            ["disbursalDate"] = disbursalDate,
            ["paymentFrequency"] = paymentFrequency,
            ["interestRateChanges"] = rates ?? new[] { new { newInterestRate = 5.25m, effectiveDate = "2000-01-01" } },
            ["version"] = version,
        };

    private sealed record AccountDto(Guid Id);

    public static async Task<Guid> CreateAccountAsync(
        HttpClient client,
        string description = "Offset account",
        string currencyCode = "AUD")
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            new { description, currencyCode });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountDto>())!.Id;
    }

    // Seeds a transaction straight into the database; a null balance is a balance-less row.
    public static async Task SeedTransactionAsync(
        SqlServerFixture fixture,
        Guid accountId,
        DateOnly date,
        decimal? balance,
        string description = "Seeded",
        decimal amount = 1m,
        Clutch.API.Domain.Transactions.TransactionDirection direction =
            Clutch.API.Domain.Transactions.TransactionDirection.Incoming)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(Clutch.API.Domain.Shared.Currency.TryGet("AUD", out var currency));
        var nextSequence = (await db.Transactions
            .Where(existing => existing.AccountId == accountId && existing.TransactionDate == date)
            .MaxAsync(existing => (int?)existing.Sequence) ?? 0) + 1;
        Assert.True(Clutch.API.Domain.Transactions.Transaction.TryCreate(
            accountId,
            date,
            description,
            amount,
            direction,
            balance,
            nextSequence,
            currency!,
            DateTimeOffset.UtcNow,
            out var transaction));
        db.Transactions.Add(transaction!);
        await db.SaveChangesAsync();
    }

    public static string MortgagePath(Guid accountId) => $"/api/accounts/{accountId}/mortgage";

    // Saves mortgage details on the account (version 0 for an account with none) and returns them.
    public static async Task<MortgageDto> SaveAsync(
        HttpClient client,
        Guid accountId,
        object? body = null,
        int version = 0)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Put,
            MortgagePath(accountId),
            body ?? Body(version: version));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MortgageDto>())!;
    }

    // An account and its saved mortgage details, in one step.
    public static async Task<(Guid AccountId, MortgageDto Mortgage)> CreateMortgageAccountAsync(
        HttpClient client,
        string description = "Home loan",
        object? body = null)
    {
        var accountId = await CreateAccountAsync(client, description);
        return (accountId, await SaveAsync(client, accountId, body));
    }

    public static async Task<MortgageDto> GetAsync(HttpClient client, Guid accountId)
    {
        using var response = await client.GetAsync(MortgagePath(accountId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MortgageDto>())!;
    }

    public static async Task<List<MortgageDto>> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/mortgages");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<MortgageDto>>())!;
    }

    internal static readonly TimeProvider LateClock =
        new FixedTimeProvider(new DateTimeOffset(9999, 12, 20, 0, 0, 0, TimeSpan.Zero));

    internal static object LateWeeklyBody(int duration, int? version = 0) =>
        Body(
            duration: duration,
            disbursalDate: "9999-12-10",
            paymentFrequency: "Weekly",
            rates: new[] { new { newInterestRate = 5m, effectiveDate = "9999-12-10" } },
            version: version);

    internal static void UseClock(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder, TimeProvider clock) =>
        builder.ConfigureServices(services =>
        {
            Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions
                .RemoveAll<TimeProvider>(services);
            services.AddSingleton(clock);
        });

    internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public static async Task<ProblemDto> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDto>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;

    public static async Task<List<(string EventCode, string Description)>> AuditsAsync(
        SqlServerFixture fixture,
        string descriptionContains)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            db.Audits.Where(audit => audit.EventCode.StartsWith("Mortgage")
                && audit.Description.Contains(descriptionContains)));
        return rows.Select(row => (row.EventCode, row.Description)).ToList();
    }
}

using System.Collections.Concurrent;
using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class CashAtBankDeltaLoggingTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Reads_and_rejections_are_logged_without_amounts_or_descriptions()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await CreateAccountAsync(client, "Distinctive Dashboard Name");
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), 7654321.09m);
        var income = await CreateAccountAsync(client, "Distinctive Income Name");
        await SeedTransactionAsync(
            fixture, income, new DateOnly(2026, 1, 11), null, "Distinctive Rent Text", 8765432.10m);
        var asset = await Assets.AssetTestSupport.CreateAsync(client, Assets.AssetTestSupport.Body("Distinctive Asset Name"));
        await Assets.AssetTestSupport.SaveRulesAsync(
            client,
            asset,
            [Assets.AssetTestSupport.Income(income, "Distinctive Rent Text")],
            [Assets.AssetTestSupport.Expense(accountId)]);

        using var read = await client.GetAsync(
            $"/api/dashboard/cash-at-bank-delta?asOf={DateTime.UtcNow:yyyy-MM-dd}");
        using var rejected = await client.GetAsync("/api/dashboard/cash-at-bank-delta?asOf=nope");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var logs = provider.Entries.Where(entry => entry.Category.Contains("CashAtBankDeltaService")).ToList();
        Assert.Equal(2, logs.Count);
        Assert.Contains(logs, entry => entry.Text.Contains("ChartCount=1"));
        Assert.DoesNotContain(logs, entry => entry.Text.Contains("NetPositionCount") || entry.Text.Contains("AssetChartCount"));
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("7654321", entry.Text);
            Assert.DoesNotContain("Distinctive Dashboard Name", entry.Text);
            Assert.DoesNotContain("8765432", entry.Text);
            Assert.DoesNotContain("Distinctive Rent Text", entry.Text);
            Assert.DoesNotContain("Distinctive Asset Name", entry.Text);
        });
    }

    private sealed record Entry(string Category, string Text);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<Entry> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Capture(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class Capture(string category, ConcurrentQueue<Entry> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                    ? string.Join(' ', pairs.Select(pair => $"{pair.Key}={pair.Value}"))
                    : string.Empty;
                sink.Enqueue(new Entry(category, $"{formatter(state, exception)} {values}"));
            }
        }
    }
}

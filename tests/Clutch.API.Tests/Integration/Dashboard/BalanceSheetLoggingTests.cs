using System.Collections.Concurrent;
using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Dashboard;

[Collection(SqlServerCollection.Name)]
public sealed class BalanceSheetLoggingTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Reads_and_rejections_are_logged_without_amounts_names_or_descriptions()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(provider)));
        using var client = await SignedInClientAsync(factory);
        var accountId = await CreateAccountAsync(client, "Distinctive Sheet Account");
        await SeedTransactionAsync(fixture, accountId, new DateOnly(2026, 1, 10), -7654321.09m);
        await Assets.AssetTestSupport.CreateAsync(client, Assets.AssetTestSupport.Body("Distinctive Sheet Asset"));

        using var read = await client.GetAsync($"/api/balance-sheet?asOf={DateTime.UtcNow:yyyy-MM-dd}");
        using var rejected = await client.GetAsync("/api/balance-sheet?asOf=nope");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var logs = provider.Entries.Where(entry => entry.Category.Contains("BalanceSheetService")).ToList();
        Assert.Equal(2, logs.Count);
        Assert.Contains(logs, entry => entry.Text.Contains("SheetCount=1"));
        Assert.Contains(logs, entry => entry.Text.Contains("StatusCode=400"));
        Assert.All(provider.Entries, entry =>
        {
            Assert.DoesNotContain("7654321", entry.Text);
            Assert.DoesNotContain("Distinctive Sheet Account", entry.Text);
            Assert.DoesNotContain("Distinctive Sheet Asset", entry.Text);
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

using System.Diagnostics;
using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;

namespace Clutch.API.Tests.Integration.Telemetry;

[Collection(SqlServerCollection.Name)]
public sealed class TelemetryExportTests(SqlServerFixture fixture)
{
    private static readonly string[] AllowedTags =
    [
        "http.request.method", "http.route", "http.response.status_code", "url.scheme",
        "server.address", "server.port", "network.protocol.version", "error.type",
    ];

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Logs_are_exported_with_their_named_values_and_the_request_trace_id()
    {
        var exported = new Exported();
        using var factory = Factory(exported);
        using var client = await SignedInClientAsync(factory);
        var traceId = Trace(client);

        var created = await CreateAsync(client, Body());

        var record = Assert.Single(
            exported.Logs(),
            log => log.TraceId == traceId && log.FormattedMessage == $"Asset {created.Id} was created.");
        Assert.NotEqual(default, record.SpanId);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, record.LogLevel);
        Assert.Contains(record.Attributes!, pair => pair.Key == "AssetId" && created.Id.Equals(pair.Value));
        Assert.Contains(record.Attributes!, pair => pair.Key == "{OriginalFormat}");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task One_redacted_span_is_exported_per_request_and_metrics_are_still_exported()
    {
        var exported = new Exported();
        using var factory = Factory(exported);
        using var client = await SignedInClientAsync(factory);
        var created = await CreateAsync(client, Body());
        var traceId = Trace(client);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("agentmarker/1.0");

        using var response = await client.GetAsync($"/api/assets/{created.Id}/edit-status?q=querymarker");

        var span = await exported.SpanAsync(traceId);
        Assert.Equal(ActivityKind.Server, span.Kind);
        Assert.StartsWith("GET /api/assets/{", span.DisplayName);
        Assert.True(span.Duration > TimeSpan.Zero);
        var tags = span.TagObjects.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("GET", tags["http.request.method"]);
        Assert.Contains("{", (string)tags["http.route"]!);
        Assert.Equal((int)response.StatusCode, tags["http.response.status_code"]);
        Assert.Equal("https", tags["url.scheme"]);
        Assert.All(tags.Keys, key => Assert.Contains(key, AllowedTags));
        Assert.Empty(span.Events);

        factory.Services.GetRequiredService<MeterProvider>().ForceFlush();
        Assert.Contains(exported.Metrics, metric => metric.MeterName.StartsWith("Clutch.API", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_failed_database_save_exports_no_marker_or_exception_message()
    {
        var exported = new Exported();
        using var factory = Factory(exported);
        using var client = await SignedInClientAsync(factory);
        var traceId = Trace(client);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("agentmarker/1.0");
        client.DefaultRequestHeaders.Add("Authorization", "Bearer tokenmarker");
        client.DefaultRequestHeaders.Add("Cookie", "extra=cookiemarker");
        client.DefaultRequestHeaders.Add("tracestate", "vendor=statemarker");
        await QueryAsync(fixture, db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER TR_Test_FailTelemetryAudit ON Audit AFTER INSERT AS "
            + "RAISERROR('dbmessagemarker', 16, 1);"));
        try
        {
            using var response = await SendAsync(
                client, HttpMethod.Post, "/api/assets?q=querymarker", Body("bodymarker"));

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            await QueryAsync(fixture, db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER TR_Test_FailTelemetryAudit"));
        }

        var span = await exported.SpanAsync(traceId);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        var tags = span.TagObjects.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("/api/assets", ((string)tags["http.route"]!).TrimEnd('/'));
        Assert.Equal(500, tags["http.response.status_code"]);
        Assert.Contains("error.type", tags.Keys);
        Assert.All(tags.Keys, key => Assert.Contains(key, AllowedTags));
        var exception = Assert.Single(span.Events);
        Assert.Equal("exception", exception.Name);
        Assert.Equal(["exception.stacktrace", "exception.type"], exception.Tags.Select(tag => tag.Key).Order());

        var logs = exported.Logs().Where(log => log.TraceId == traceId).ToList();
        Assert.Contains(logs, log => log.Attributes!.Any(pair => pair.Key == "exception.stacktrace"));
        var text = string.Join('\n', logs.SelectMany(log => (log.Attributes ?? [])
                .Select(pair => $"{pair.Key}={pair.Value}")
                .Append(log.FormattedMessage)
                .Append(log.Body)
                .Append(log.Exception?.ToString()))
            .Concat(tags.Select(pair => $"{pair.Key}={pair.Value}"))
            .Concat(exception.Tags.Select(pair => $"{pair.Key}={pair.Value}"))
            .Append(span.DisplayName)
            .Append(span.StatusDescription)
            .Append(span.TraceStateString));
        Assert.DoesNotContain("marker", text);
        Assert.DoesNotContain("exception.message", text);
        Assert.DoesNotContain("@example.test", text);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("http://127.0.0.1:1")]
    [InlineData(null)]
    public async Task Requests_succeed_when_the_destination_is_unreachable_or_unset(string? endpoint)
    {
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", endpoint));
        using var client = await SignedInClientAsync(factory);

        var created = await CreateAsync(client, Body());

        factory.Services.GetRequiredService<TracerProvider>().ForceFlush(2000);
        using var response = await client.GetAsync("/api/assets");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private WebApplicationFactory<Program> Factory(Exported exported) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.ConfigureOpenTelemetryLoggerProvider(logs => logs.AddInMemoryExporter(exported.LogSink));
            services.ConfigureOpenTelemetryTracerProvider(traces => traces.AddInMemoryExporter(exported.SpanSink));
            services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(exported.Metrics));
        }));

    /// <summary>Puts the client's later requests in a trace of their own, so they can be found.</summary>
    private static ActivityTraceId Trace(HttpClient client)
    {
        var traceId = ActivityTraceId.CreateRandom();
        client.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        return traceId;
    }

    private sealed class Exported
    {
        public List<LogRecord> LogSink { get; } = [];

        public List<Activity> SpanSink { get; } = [];

        public List<Metric> Metrics { get; } = [];

        public List<LogRecord> Logs() => [.. LogSink.ToArray()];

        /// <summary>
        /// The one server span of the trace's request. A span ends after its response is sent,
        /// and the antiforgery token request shares the trace, so that one is left out.
        /// </summary>
        public async Task<Activity> SpanAsync(ActivityTraceId traceId)
        {
            Activity[] Found() => [.. SpanSink.ToArray().Where(span => span.TraceId == traceId
                && !span.DisplayName.Contains("csrf-token", StringComparison.Ordinal))];
            for (var attempt = 0; attempt < 100 && Found().Length == 0; attempt++)
            {
                await Task.Delay(50);
            }

            return Assert.Single(Found());
        }
    }
}

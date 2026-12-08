using Clutch.API.Infrastructure.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Logs;

namespace Clutch.API.Tests.Unit.Telemetry;

public sealed class RedactingLogProcessorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_exception_is_exported_as_type_and_stack_trace_without_its_message(bool alreadyRedacted)
    {
        var records = new List<LogRecord>();
        using var provider = Provider(records);
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Clutch.Test");
        Exception exception = new InvalidOperationException("secret-message");

        logger.LogError(
            alreadyRedacted ? new RedactedException(exception) : exception, "Saving {Thing} failed.", "widget");

        var record = Assert.Single(records);
        Assert.Null(record.Exception);
        var attributes = record.Attributes!.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("System.InvalidOperationException", attributes["exception.type"]);
        Assert.StartsWith("System.InvalidOperationException", (string)attributes["exception.stacktrace"]!);
        Assert.False(attributes.ContainsKey("exception.message"));
        Assert.Equal("widget", attributes["Thing"]);
        Assert.Equal("Saving {Thing} failed.", attributes["{OriginalFormat}"]);
        Assert.Equal("Saving widget failed.", record.FormattedMessage);
        Assert.DoesNotContain(attributes.Values, value => value?.ToString()?.Contains("secret") == true);
    }

    // EF Core's retry message does this: the exception is a template value, not the record's.
    [Fact]
    public void An_exception_passed_as_a_named_value_is_exported_without_its_message()
    {
        var records = new List<LogRecord>();
        using var provider = Provider(records);
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Clutch.Test");

        logger.LogInformation(
            "Retrying after {Delay}ms. {Error}", 5, new InvalidOperationException("secret-message"));

        var record = Assert.Single(records);
        var attributes = record.Attributes!.ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("System.InvalidOperationException", attributes["Error"]);
        Assert.Equal(5, attributes["Delay"]);
        Assert.Equal("System.InvalidOperationException", attributes["exception.type"]);
        Assert.Equal("Retrying after {Delay}ms. {Error}", record.FormattedMessage);
        Assert.Equal("Retrying after {Delay}ms. {Error}", record.Body);
        Assert.DoesNotContain(attributes.Values, value => value?.ToString()?.Contains("secret") == true);
    }

    [Theory]
    [InlineData("Microsoft.AspNetCore.Hosting.Diagnostics")]
    [InlineData("System.Net.Http.HttpClient")]
    [InlineData("System.Net.Http.HttpClient.Default.LogicalHandler")]
    [InlineData("Microsoft.EntityFrameworkCore.Update")]
    [InlineData("Microsoft.EntityFrameworkCore.Query")]
    public void Dropped_categories_are_not_exported(string category)
    {
        var records = new List<LogRecord>();
        using var provider = Provider(records);
        var factory = provider.GetRequiredService<ILoggerFactory>();

        factory.CreateLogger(category).LogCritical("https://example.test/?token=secret");
        factory.CreateLogger("Clutch.Test").LogInformation("kept");

        Assert.Equal("kept", Assert.Single(records).FormattedMessage);
    }

    private static ServiceProvider Provider(List<LogRecord> records) =>
        new ServiceCollection()
            .AddLogging(logging => logging
                .AddOpenTelemetry(options =>
                {
                    options.IncludeFormattedMessage = true;
                    options.AddProcessor(new RedactingLogProcessor());
                    options.AddInMemoryExporter(records);
                })
                .DropUnsafeCategoriesFromExport())
            .BuildServiceProvider();
}

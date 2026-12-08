using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Clutch.API.Infrastructure.Telemetry;

/// <summary>
/// Replaces a record's exception with its type and message-free stack trace, whether it is the
/// record's exception or one of its named values. Register it before any exporter.
/// </summary>
public sealed class RedactingLogProcessor : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord data)
    {
        var attributes = data.Attributes ?? [];
        var argument = attributes.Select(pair => pair.Value).OfType<Exception>().FirstOrDefault();
        if (argument is not null)
        {
            // The formatted message already holds the exception's text, so the template replaces it.
            var template = attributes.FirstOrDefault(pair => pair.Key == "{OriginalFormat}").Value as string;
            data.FormattedMessage = template;
            data.Body = template;
            attributes =
            [
                .. attributes.Select(pair => pair.Value is Exception value
                    ? new(pair.Key, ExceptionRedaction.TypeName(value))
                    : pair),
            ];
        }

        if ((data.Exception ?? argument) is not { } exception)
        {
            return;
        }

        data.Attributes =
        [
            .. attributes.Where(pair => pair.Key is not ("exception.type" or "exception.stacktrace")),
            new("exception.type", ExceptionRedaction.TypeName(exception)),
            new("exception.stacktrace", ExceptionRedaction.StackTrace(exception)),
        ];
        data.Exception = null;
    }
}

public static class RedactingLogExtensions
{
    // The first two log full URLs; the EF Core two put the whole exception text in the message.
    private static readonly string[] UnsafeCategories =
    [
        "Microsoft.AspNetCore.Hosting.Diagnostics",
        "System.Net.Http.HttpClient",
        "Microsoft.EntityFrameworkCore.Update",
        "Microsoft.EntityFrameworkCore.Query",
    ];

    /// <summary>
    /// Keeps those categories out of the OpenTelemetry provider only. A processor cannot discard a
    /// record, so this is a logging filter.
    /// </summary>
    public static ILoggingBuilder DropUnsafeCategoriesFromExport(this ILoggingBuilder logging)
    {
        foreach (var category in UnsafeCategories)
        {
            logging.AddFilter<OpenTelemetryLoggerProvider>(category, LogLevel.None);
        }

        return logging;
    }
}

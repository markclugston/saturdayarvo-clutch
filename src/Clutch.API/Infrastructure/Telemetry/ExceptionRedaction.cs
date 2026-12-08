using System.Text;

namespace Clutch.API.Infrastructure.Telemetry;

/// <summary>
/// An exception's types and stack traces without its messages, which can quote stored or
/// submitted values. Never reads <see cref="Exception.Message"/> or <c>ToString()</c>.
/// </summary>
public static class ExceptionRedaction
{
    public static string TypeName(Exception exception) =>
        exception is RedactedException redacted
            ? redacted.OriginalTypeName
            : exception.GetType().FullName ?? exception.GetType().Name;

    public static string StackTrace(Exception exception)
    {
        if (exception is RedactedException redacted)
        {
            return redacted.ToString();
        }

        var text = new StringBuilder();
        Append(text, exception);
        return text.ToString();
    }

    private static void Append(StringBuilder text, Exception exception)
    {
        text.Append(TypeName(exception));
        if (exception.StackTrace is { } frames)
        {
            text.Append('\n').Append(frames);
        }

        IEnumerable<Exception> inner = exception is AggregateException aggregate
            ? aggregate.InnerExceptions
            : exception.InnerException is { } single ? [single] : [];
        foreach (var next in inner)
        {
            text.Append("\n ---> ");
            Append(text, next);
        }
    }
}

/// <summary>Stands in for an exception in a log call, so no log provider receives its message.</summary>
public sealed class RedactedException : Exception
{
    private readonly string _stackTrace;

    public RedactedException(Exception original)
        : base(string.Empty)
    {
        OriginalTypeName = ExceptionRedaction.TypeName(original);
        _stackTrace = ExceptionRedaction.StackTrace(original);
    }

    public string OriginalTypeName { get; }

    public override string StackTrace => _stackTrace;

    public override string ToString() => _stackTrace;
}

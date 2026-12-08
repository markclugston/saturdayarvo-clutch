using Clutch.API.Infrastructure.Telemetry;

namespace Clutch.API.Tests.Unit.Telemetry;

public sealed class ExceptionRedactionTests
{
    [Fact]
    public void Stack_trace_names_the_type_and_frames_and_never_the_message()
    {
        var exception = Thrown(new InvalidOperationException("secret-outer"));

        var text = ExceptionRedaction.StackTrace(exception);

        Assert.StartsWith("System.InvalidOperationException", text);
        Assert.Contains(nameof(Thrown), text);
        Assert.DoesNotContain("secret", text);
        Assert.Equal("System.InvalidOperationException", ExceptionRedaction.TypeName(exception));
    }

    [Fact]
    public void Inner_exceptions_are_listed_outermost_first_without_messages()
    {
        var inner = Thrown(new ArgumentException("secret-inner"));
        var exception = Thrown(new InvalidOperationException("secret-outer", inner));

        var text = ExceptionRedaction.StackTrace(exception);

        Assert.Contains(" ---> System.ArgumentException", text);
        Assert.True(
            text.IndexOf("InvalidOperationException", StringComparison.Ordinal)
            < text.IndexOf("ArgumentException", StringComparison.Ordinal));
        Assert.DoesNotContain("secret", text);
    }

    [Fact]
    public void Every_inner_exception_of_an_aggregate_is_listed()
    {
        var exception = new AggregateException(
            "secret-outer", new ArgumentException("secret-one"), new FormatException("secret-two"));

        var text = ExceptionRedaction.StackTrace(exception);

        Assert.Contains(" ---> System.ArgumentException", text);
        Assert.Contains(" ---> System.FormatException", text);
        Assert.DoesNotContain("secret", text);
    }

    [Fact]
    public void Redacted_exception_has_no_message_and_keeps_the_original_type()
    {
        var original = Thrown(new InvalidOperationException("secret-outer", new ArgumentException("secret-inner")));

        var redacted = new RedactedException(original);

        Assert.Empty(redacted.Message);
        Assert.Null(redacted.InnerException);
        Assert.Equal("System.InvalidOperationException", redacted.OriginalTypeName);
        Assert.Equal(ExceptionRedaction.StackTrace(original), redacted.ToString());
        Assert.Equal(redacted.ToString(), redacted.StackTrace);
        Assert.Equal("System.InvalidOperationException", ExceptionRedaction.TypeName(redacted));
        Assert.Equal(redacted.ToString(), ExceptionRedaction.StackTrace(redacted));
    }

    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }
}

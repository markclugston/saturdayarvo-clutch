using System.Diagnostics;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Infrastructure.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clutch.API.Tests.Unit;

public sealed class ApiExceptionHandlerTests
{
    private static ApiExceptionHandler Handler() => new(NullLogger<ApiExceptionHandler>.Instance, null!);

    [Fact]
    public async Task Client_aborted_request_is_handled_as_client_closed_request()
    {
        using var aborted = new CancellationTokenSource();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        await aborted.CancelAsync();

        var handled = await Handler().TryHandleAsync(
            context, new OperationCanceledException(aborted.Token), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task Cancellation_while_the_client_is_still_connected_is_a_server_error()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await Handler().TryHandleAsync(
            context, new OperationCanceledException(), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
    }

    [Fact]
    public async Task Unhandled_exception_is_logged_redacted_with_the_existing_template()
    {
        var logger = new CapturingLogger<ApiExceptionHandler>();
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await new ApiExceptionHandler(logger, null!).TryHandleAsync(
            context, new InvalidOperationException("secret-message"), CancellationToken.None);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Unhandled request exception of type {ExceptionType}.", entry.Template);
        var redacted = Assert.IsType<RedactedException>(entry.Exception);
        Assert.Equal("System.InvalidOperationException", redacted.OriginalTypeName);
        Assert.DoesNotContain("secret", redacted.ToString());
    }

    [Fact]
    public async Task Unhandled_exception_is_added_to_the_current_span_without_its_message()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        using var activity = new Activity("request").Start();

        await Handler().TryHandleAsync(
            context, new InvalidOperationException("secret-message"), CancellationToken.None);

        var added = Assert.Single(activity.Events);
        Assert.Equal("exception", added.Name);
        Assert.Equal(["exception.stacktrace", "exception.type"], added.Tags.Select(tag => tag.Key).Order());
        Assert.DoesNotContain(added.Tags, tag => tag.Value!.ToString()!.Contains("secret"));
        Assert.Equal("System.InvalidOperationException", activity.GetTagItem("error.type"));
    }
}

using System.Globalization;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Budget;
using Microsoft.AspNetCore.Http.Features;

namespace Clutch.API.Api.Endpoints;

/// <summary>
/// The Budget page's server-sent events (contracts/ui.md): the caller's own view revision and
/// nothing else, with a comment line to keep proxies from closing a quiet stream.
/// </summary>
internal static class BudgetEventStream
{
    private const int MaximumIdDigits = 19;
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The longest a stream stays open. The browser then reconnects and is authorised again, so a
    /// sign-out on another instance ends access within this time (SEC-001).
    /// </summary>
    public static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(10);

    /// <param name="signInExpiresAtUtc">When the caller's sign-in expires; the stream ends by then.</param>
    public static async Task WriteAsync(
        HttpContext context,
        string ownerUserId,
        DateTimeOffset? signInExpiresAtUtc,
        BudgetEventsHub hub,
        TimeProvider timeProvider,
        CancellationToken stopping)
    {
        using var subscription = hub.Subscribe(ownerUserId)
            ?? throw new ApiProblemException(
                StatusCodes.Status429TooManyRequests,
                "Too many open pages.",
                "Close another Budget page and try again.");
        var lifetime = MaximumLifetime;
        if (signInExpiresAtUtc - timeProvider.GetUtcNow() is { } remaining && remaining < lifetime)
        {
            lifetime = remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        // Ending by lifetime or sign-out closes the response normally; the browser reconnects.
        using var expired = new CancellationTokenSource(lifetime, timeProvider);
        using var closing = CancellationTokenSource.CreateLinkedTokenSource(expired.Token, subscription.Ended);
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(
            context.RequestAborted, stopping, closing.Token);
        var lastSent = LastEventId(context.Request.Headers["Last-Event-ID"].ToString());
        try
        {
            // Subscribed first, so a change between this read and the wait is not missed.
            var current = await hub.CurrentAsync(ownerUserId, ended.Token);
            var response = context.Response;
            response.ContentType = "text/event-stream";
            response.Headers.CacheControl = "no-cache";
            context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            if (lastSent is null || current > lastSent)
            {
                await SendAsync(response, current, ended.Token);
                lastSent = current;
            }

            await response.Body.FlushAsync(ended.Token);
            while (true)
            {
                using var quiet = CancellationTokenSource.CreateLinkedTokenSource(ended.Token);
                quiet.CancelAfter(KeepAlive);
                try
                {
                    var revision = await subscription.Revisions.ReadAsync(quiet.Token);
                    if (revision <= lastSent)
                    {
                        continue;
                    }

                    await SendAsync(response, revision, ended.Token);
                    lastSent = revision;
                }
                catch (OperationCanceledException) when (!ended.IsCancellationRequested)
                {
                    await response.WriteAsync(": keep-alive\n\n", ended.Token);
                }

                await response.Body.FlushAsync(ended.Token);
            }
        }
        catch (OperationCanceledException) when (ended.IsCancellationRequested)
        {
            // The page closed or the instance is stopping.
        }
    }

    // Anything but a non-negative integer is ignored, as though absent, and never echoed.
    private static long? LastEventId(string header) =>
        header.Length is > 0 and <= MaximumIdDigits
        && long.TryParse(header, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    private static Task SendAsync(HttpResponse response, long revision, CancellationToken cancellationToken) =>
        response.WriteAsync(
            string.Create(CultureInfo.InvariantCulture, $"id: {revision}\nevent: categorised\ndata: {revision}\n\n"),
            cancellationToken);
}

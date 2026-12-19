using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Categorisation;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetEventsTests(SqlServerFixture fixture)
{
    private const string Path = "/api/budget-review/events";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signing_in_is_required()
    {
        using var client = CreateClient(fixture.Factory);

        using var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    [InlineData("99999999999999999999999999")]
    [Trait("Category", "SqlServer")]
    public async Task The_first_event_is_the_current_revision_and_later_runs_send_more(string? lastEventId)
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var other = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        await user.SeedRowAsync("Snap Fitness");

        using var stream = await Events.OpenAsync(user.Client, lastEventId);
        Assert.Equal("text/event-stream", stream.Response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("0", await stream.NextAsync());

        // Another user's changes are never sent.
        var otherGym = await other.CategoryAsync("Gym");
        var theirs = await other.SeedRowAsync("Snap Fitness");
        await other.SeedRowAsync("Snap Fitness");
        await other.AllocateRowsAsync(otherGym, theirs);
        await other.DrainAsync();
        await user.AllocateRowsAsync(gym, chosen);
        await user.DrainAsync();

        Assert.Equal("1", await stream.NextAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_relearn_is_announced_on_connect_and_on_each_rise_to_its_owner_only()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var other = await EngineUser.CreateAsync(fixture);
        using var stream = await Events.OpenAsync(user.Client, null);
        Assert.Equal(("categorised", "0"), await stream.NextEventAsync());

        await RelearnApi.StartAsync(other);
        await RelearnApi.StartAsync(user);
        var (name, revision) = await stream.NextEventAsync();
        Assert.Equal("relearn", name);
        Assert.True(long.Parse(revision, System.Globalization.CultureInfo.InvariantCulture) > 0);

        await RelearnApi.CancelAsync(user);
        var (nextName, next) = await stream.NextEventAsync();
        Assert.Equal("relearn", nextName);
        Assert.True(long.Parse(next, System.Globalization.CultureInfo.InvariantCulture)
            > long.Parse(revision, System.Globalization.CultureInfo.InvariantCulture));

        // A connection made later hears the current revision at once.
        using var reconnect = await Events.OpenAsync(user.Client, null);
        Assert.Equal(("categorised", "0"), await reconnect.NextEventAsync());
        Assert.Equal(("relearn", next), await reconnect.NextEventAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_change_saved_by_another_instance_is_sent()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var gym = await user.CategoryAsync("Gym");
        var chosen = await user.SeedRowAsync("Snap Fitness");
        await user.SeedRowAsync("Snap Fitness");
        await using var second = new SqlServerFixture.TestApiFactory(fixture.ConnectionString);
        using var otherClient = await user.SignInElsewhereAsync(second);
        await user.AllocateRowsAsync(gym, chosen);

        using var stream = await Events.OpenAsync(otherClient, null);
        Assert.Equal("0", await stream.NextAsync());
        await user.DrainAsync();

        Assert.Equal("1", await stream.NextAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_quiet_stream_sends_a_keep_alive_comment()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var stream = await Events.OpenAsync(user.Client, null);
        Assert.Equal("0", await stream.NextAsync());

        Assert.Equal(": keep-alive", await stream.NextCommentAsync());
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_sixth_open_stream_is_refused()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        var streams = new List<Events>();
        try
        {
            for (var index = 0; index < 5; index++)
            {
                streams.Add(await Events.OpenAsync(user.Client, null));
            }

            using var response = await user.Client.GetAsync(Path, HttpCompletionOption.ResponseHeadersRead);

            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        finally
        {
            streams.ForEach(stream => stream.Dispose());
        }
    }

    // SEC-001: a stream never outlives the sign-in that opened it.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Signing_out_ends_the_open_stream()
    {
        using var user = await EngineUser.CreateAsync(fixture);
        using var stream = await Events.OpenAsync(user.Client, null);
        Assert.Equal("0", await stream.NextAsync());

        using var logout = await SendAsync(user.Client, HttpMethod.Post, "/api/security/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        await stream.EndAsync();
        using var reconnect = await user.Client.GetAsync(Path, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.Unauthorized, reconnect.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_stream_ends_when_its_sign_in_expires()
    {
        var signIn = TimeSpan.FromSeconds(6);
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options =>
                {
                    options.ExpireTimeSpan = signIn;
                    options.SlidingExpiration = false;
                })));
        using var user = await EngineUser.CreateAsync(factory);
        using var stream = await Events.OpenAsync(user.Client, null);
        Assert.Equal("0", await stream.NextAsync());

        await stream.EndAsync();
        // The stream's timer can fire a moment before the clock is past the expiry, which is when the
        // sign-in is refused.
        await Task.Delay(TimeSpan.FromSeconds(1));
        using var reconnect = await user.Client.GetAsync(Path, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.Unauthorized, reconnect.StatusCode);
    }

    // SEC-001: the stream reconnects by itself, so it must not keep an idle sign-in alive.
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Opening_a_stream_does_not_renew_the_sign_in()
    {
        var clock = new MovableClock();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<CookieAuthenticationOptions>(
                    IdentityConstants.ApplicationScheme, options => options.TimeProvider = clock);
                services.Configure<SecurityStampValidatorOptions>(options => options.TimeProvider = clock);
            }));
        using var user = await EngineUser.CreateAsync(factory);
        // Past half of the sign-in's life and past the security stamp's check, both of which renew it.
        clock.Ahead = TimeSpan.FromHours(5);

        using (var stream = await Events.OpenAsync(user.Client, null))
        {
            Assert.DoesNotContain(SignInCookies(stream.Response), _ => true);
        }

        using var page = await user.Client.GetAsync("/api/budget-review?month=2026-01");
        Assert.NotEmpty(SignInCookies(page));

        static IEnumerable<string> SignInCookies(HttpResponseMessage response) =>
            response.Headers.TryGetValues("Set-Cookie", out var cookies)
                ? cookies.Where(cookie => cookie.StartsWith(".AspNetCore.Identity.Application", StringComparison.Ordinal))
                : [];
    }

    private sealed class MovableClock : TimeProvider
    {
        public TimeSpan Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead;
    }

    private sealed class Events(HttpResponseMessage response, StreamReader reader) : IDisposable
    {
        public HttpResponseMessage Response { get; } = response;

        public static async Task<Events> OpenAsync(HttpClient client, string? lastEventId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Path);
            if (lastEventId is not null)
            {
                request.Headers.TryAddWithoutValidation("Last-Event-ID", lastEventId);
            }

            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return new Events(response, new StreamReader(await response.Content.ReadAsStreamAsync()));
        }

        // The data of the next event, skipping keep-alive comments.
        public async Task<string> NextAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line.StartsWith("data: ", StringComparison.Ordinal))
                {
                    return line["data: ".Length..];
                }
            }

            throw new InvalidOperationException("The stream ended.");
        }

        // The name and data of the next event, skipping keep-alive comments.
        public async Task<(string Name, string Data)> NextEventAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var name = "message";
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line.StartsWith("event: ", StringComparison.Ordinal))
                {
                    name = line["event: ".Length..];
                }
                else if (line.StartsWith("data: ", StringComparison.Ordinal))
                {
                    return (name, line["data: ".Length..]);
                }
            }

            throw new InvalidOperationException("The stream ended.");
        }

        public async Task<string> NextCommentAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line.StartsWith(':'))
                {
                    return line;
                }
            }

            throw new InvalidOperationException("The stream ended.");
        }

        // Completes when the server closes the stream; fails if it stays open.
        public async Task EndAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            while (await reader.ReadLineAsync(timeout.Token) is not null)
            {
            }
        }

        public void Dispose()
        {
            reader.Dispose();
            Response.Dispose();
        }
    }
}

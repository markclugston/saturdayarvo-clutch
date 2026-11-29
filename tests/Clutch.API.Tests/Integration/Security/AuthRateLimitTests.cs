using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clutch.API.Application.Security;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Clutch.API.Tests.Integration.Assets.AssetTestSupport;
using static Clutch.API.Tests.Integration.Security.SecurityTestSupport;

namespace Clutch.API.Tests.Integration.Security;

[Collection(SqlServerCollection.Name)]
public sealed class AuthRateLimitTests(SqlServerFixture fixture)
{
    private static Dictionary<string, string?> Limits(
        int signIn = 1000,
        int registration = 1000,
        string signInWindow = "00:01:00") =>
        new()
        {
            ["Security:RateLimits:SignInPermitLimit"] = signIn.ToString(),
            ["Security:RateLimits:SignInWindow"] = signInWindow,
            ["Security:RateLimits:RegistrationPermitLimit"] = registration.ToString(),
        };

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Sign_in_beyond_the_limit_is_refused_without_checking_the_password()
    {
        using var factory = Factory(fixture, Limits(signIn: 3));
        var address = UniqueAddress();
        using var client = Client(factory, address);
        var email = await RegisterAsync(client);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var wrong = await PostJsonAsync(
                client,
                "/api/security/login",
                new { email, password = "Wrong-password-1!" });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        using var refused = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email, password = Password });
        using var unknown = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email = $"{Guid.NewGuid():N}@example.test", password = Password });

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, unknown.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter);
        var problem = await ProblemJsonAsync(refused);
        Assert.Equal("Too many attempts.", problem.GetProperty("title").GetString());
        Assert.Equal("Too many attempts. Try again later.", problem.GetProperty("detail").GetString());
        var unknownProblem = await ProblemJsonAsync(unknown);
        Assert.Equal(problem.GetProperty("title").GetString(), unknownProblem.GetProperty("title").GetString());
        Assert.Equal(problem.GetProperty("detail").GetString(), unknownProblem.GetProperty("detail").GetString());
        Assert.Equal(3, await FailedAttemptsAsync(factory, email));

        // Another source is unaffected, and the per-account count still applies there.
        using var other = Client(factory, UniqueAddress());
        using var signedIn = await PostJsonAsync(
            other,
            "/api/security/login",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Registration_beyond_the_limit_is_refused_and_creates_no_account()
    {
        using var factory = Factory(fixture, Limits(registration: 2));
        using var client = Client(factory, UniqueAddress());
        await RegisterAsync(client);
        await RegisterAsync(client);
        var email = $"{Guid.NewGuid():N}@example.test";

        using var refused = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email, password = Password });

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await users.FindByEmailAsync(email));

        // Sign-in has its own limit.
        using var signIn = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, signIn.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_refused_source_is_served_again_after_the_window_and_can_still_read_its_token()
    {
        using var factory = Factory(fixture, Limits(signIn: 1, signInWindow: "00:00:01"));
        using var client = Client(factory, UniqueAddress());
        var email = await RegisterAsync(client);
        using var first = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email, password = "Wrong-password-1!" });
        using var refused = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        using var token = await client.GetAsync("/api/security/csrf-token");
        Assert.Equal(HttpStatusCode.OK, token.StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(2.5));

        using var signedIn = await PostJsonAsync(
            client,
            "/api/security/login",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
        using var session = await client.GetAsync("/api/security/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_refusal_is_counted_and_logged_without_credentials()
    {
        var provider = new CapturingLoggerProvider();
        using var factory = Factory(
            fixture,
            Limits(signIn: 1),
            services => services.AddSingleton<ILoggerProvider>(provider));
        var rejections = new ConcurrentBag<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == SecurityMetrics.MeterName
                && instrument.Name == "clutch.security.rate_limit.rejections")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == "endpoint")
                {
                    rejections.Add(tag.Value?.ToString() ?? string.Empty);
                }
            }
        });
        listener.Start();
        using var client = Client(factory, UniqueAddress());
        var email = await RegisterAsync(client);
        const string secret = "Very-secret-password-9!";

        using var first = await PostJsonAsync(client, "/api/security/login", new { email, password = secret });
        using var refused = await PostJsonAsync(client, "/api/security/login", new { email, password = secret });

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("sign-in", rejections);
        var refusalLogs = provider.Entries.Where(entry => entry.Text.Contains("refused by the rate limit")).ToList();
        Assert.Single(refusalLogs);
        Assert.DoesNotContain(provider.Entries, entry =>
            entry.Text.Contains(email, StringComparison.OrdinalIgnoreCase)
            || entry.Text.Contains(secret, StringComparison.Ordinal));
    }

    private static async Task<int> FailedAttemptsAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        return await users.GetAccessFailedCountAsync(user!);
    }

    private static async Task<JsonElement> ProblemJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}

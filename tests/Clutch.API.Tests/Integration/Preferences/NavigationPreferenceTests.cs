using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using Clutch.API.Application.Preferences;
using Clutch.API.Domain.Preferences;
using Clutch.API.Infrastructure.Telemetry;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Preferences;

[Collection(SqlServerCollection.Name)]
public sealed class NavigationPreferenceTests(SqlServerFixture fixture)
{
    private const string Path = "/api/preferences/navigation";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Unauthenticated_requests_are_rejected()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Missing_row_reads_unpinned_and_saved_state_round_trips()
    {
        using var client = CreateClient();
        await SignInNewUserAsync(client);

        Assert.Equal("Unpinned", await GetStateAsync(client));

        using var pin = await SendJsonAsync(client, HttpMethod.Put, new { state = "Pinned" });
        Assert.Equal(HttpStatusCode.OK, pin.StatusCode);
        Assert.Equal("Pinned", await GetStateAsync(client));

        using var unpin = await SendJsonAsync(client, HttpMethod.Put, new { state = "Unpinned" });
        Assert.Equal(HttpStatusCode.OK, unpin.StatusCode);
        Assert.Equal("Unpinned", await GetStateAsync(client));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("{}")]
    [InlineData("{\"state\":null}")]
    [InlineData("{\"state\":\"pinned\"}")]
    [InlineData("{\"state\":\"Expanded\"}")]
    [InlineData("{\"state\":5}")]
    [InlineData("{\"state\":true}")]
    [InlineData("{\"state\":{}}")]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("{\"state\":")]
    // An escaped surrogate with no partner, as a property name and as a value.
    [InlineData("{\"\\uD800\":1,\"state\":\"Pinned\"}")]
    [InlineData("{\"state\":\"\\uD800\"}")]
    public async Task Invalid_state_is_rejected_saves_nothing_and_records_invalid_outcome(string body)
    {
        using var client = CreateClient();
        await SignInNewUserAsync(client);
        var outcomes = new List<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == "Clutch.API.Preferences")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == "outcome")
                {
                    lock (outcomes)
                    {
                        outcomes.Add((string)tag.Value!);
                    }
                }
            }
        });
        listener.Start();

        using var response = await SendRawAsync(client, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.NotNull(problem);
        Assert.Equal("The navigation state is invalid.", problem.Title);
        Assert.Equal("Choose Pinned or Unpinned.", problem.Detail);
        Assert.Equal("Unpinned", await GetStateAsync(client));
        lock (outcomes)
        {
            Assert.Contains("invalid", outcomes);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Oversized_body_is_rejected_as_invalid_and_saves_nothing()
    {
        using var client = CreateClient();
        await SignInNewUserAsync(client);
        var body = "{\"state\":\"Pinned\",\"padding\":\"" + new string('x', 5000) + "\"}";

        using var response = await SendRawAsync(client, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.NotNull(problem);
        Assert.Equal("The navigation state is invalid.", problem.Title);
        Assert.Equal("Unpinned", await GetStateAsync(client));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("{\"?\":1,\"state\":\"Pinned\"}")]
    [InlineData("{\"state\":\"?\"}")]
    public async Task Bytes_that_are_not_utf8_are_rejected_as_invalid_and_save_nothing(string template)
    {
        using var client = CreateClient();
        await SignInNewUserAsync(client);
        var body = System.Text.Encoding.UTF8.GetBytes(template);
        // 0xFF is never valid in UTF-8.
        body[Array.IndexOf(body, (byte)'?')] = 0xFF;
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");

        using var response = await SendRawAsync(client, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.NotNull(problem);
        Assert.Equal("The navigation state is invalid.", problem.Title);
        Assert.Equal("Choose Pinned or Unpinned.", problem.Detail);
        Assert.Equal("Unpinned", await GetStateAsync(client));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Save_without_an_antiforgery_token_is_rejected_and_saves_nothing()
    {
        using var client = CreateClient();
        await SignInNewUserAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, Path)
        {
            Content = JsonContent.Create(new { state = "Pinned" }),
        };

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Unpinned", await GetStateAsync(client));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Unauthenticated_save_is_rejected()
    {
        using var signedIn = CreateClient();
        await SignInNewUserAsync(signedIn);
        using var anonymous = CreateClient();

        // Take a valid antiforgery token anonymously so only authentication is missing.
        using var response = await SendJsonAsync(anonymous, HttpMethod.Put, new { state = "Pinned" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Concurrent_first_saves_from_two_devices_both_succeed_and_one_state_wins()
    {
        using var firstClient = CreateClient();
        var email = await SignInNewUserAsync(firstClient);
        using var secondClient = CreateClient();
        await SignInAsync(secondClient, email);

        var saves = Enumerable.Range(0, 12)
            .Select(index => SendJsonAsync(
                index % 2 == 0 ? firstClient : secondClient,
                HttpMethod.Put,
                new { state = index % 2 == 0 ? "Pinned" : "Unpinned" }))
            .ToArray();
        var responses = await Task.WhenAll(saves);

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        var final = await GetStateAsync(firstClient);
        Assert.Contains(final, new[] { "Pinned", "Unpinned" });
        Assert.Equal(final, await GetStateAsync(secondClient));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Preference_follows_the_account_last_save_wins_and_never_leaks_between_users()
    {
        using var firstClient = CreateClient();
        var email = await SignInNewUserAsync(firstClient);
        using var pin = await SendJsonAsync(firstClient, HttpMethod.Put, new { state = "Pinned" });
        Assert.Equal(HttpStatusCode.OK, pin.StatusCode);

        using var secondClient = CreateClient();
        await SignInAsync(secondClient, email);
        Assert.Equal("Pinned", await GetStateAsync(secondClient));

        using var unpin = await SendJsonAsync(secondClient, HttpMethod.Put, new { state = "Unpinned" });
        Assert.Equal(HttpStatusCode.OK, unpin.StatusCode);
        Assert.Equal("Unpinned", await GetStateAsync(firstClient));
        Assert.Equal("Unpinned", await GetStateAsync(secondClient));

        using var pinAgain = await SendJsonAsync(firstClient, HttpMethod.Put, new { state = "Pinned" });
        Assert.Equal(HttpStatusCode.OK, pinAgain.StatusCode);
        Assert.Equal("Pinned", await GetStateAsync(secondClient));

        using var otherClient = CreateClient();
        await SignInNewUserAsync(otherClient);
        Assert.Equal("Unpinned", await GetStateAsync(otherClient));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Deleting_the_user_cascades_the_preference_row()
    {
        using var client = CreateClient();
        var email = await SignInNewUserAsync(client);
        using var pin = await SendJsonAsync(client, HttpMethod.Put, new { state = "Pinned" });
        Assert.Equal(HttpStatusCode.OK, pin.StatusCode);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.True(await dbContext.UserNavigationPreferences.AnyAsync(p => p.UserId == user.Id));

        var result = await users.DeleteAsync(user);

        Assert.True(result.Succeeded);
        Assert.False(await dbContext.UserNavigationPreferences.AsNoTracking()
            .AnyAsync(p => p.UserId == user.Id));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Migration_has_created_the_table_with_its_check_constraint()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var applied = await dbContext.Database.GetAppliedMigrationsAsync();

        Assert.Contains(applied, name => name.EndsWith("_AddNavigationPreferences", StringComparison.Ordinal));
        var constraints = await dbContext.Database
            .SqlQueryRaw<string>(
                "SELECT name AS Value FROM sys.check_constraints WHERE name = 'CK_UserNavigationPreferences_State'")
            .ToListAsync();
        Assert.Single(constraints);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Failed_save_logs_the_exception_redacted()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var logger = new CapturingLogger<NavigationPreferenceService>();
        var service = new NavigationPreferenceService(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(), TimeProvider.System, logger);

        // No such user, so the insert breaks its foreign key.
        await Assert.ThrowsAsync<DbUpdateException>(() => service.SaveAsync(
            Guid.NewGuid().ToString("N"), NavigationState.Pinned, CancellationToken.None));

        var redacted = Assert.IsType<RedactedException>(Assert.Single(logger.Entries).Exception);
        Assert.Equal(typeof(DbUpdateException).FullName, redacted.OriginalTypeName);
        Assert.Empty(redacted.Message);
    }

    private HttpClient CreateClient() =>
        fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

    private static async Task<string> SignInNewUserAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        using var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/security/register",
            new { email, password = "Test-only!Password-123" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await SignInAsync(client, email);
        return email;
    }

    private static async Task SignInAsync(HttpClient client, string email)
    {
        using var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/security/login",
            new { email, password = "Test-only!Password-123" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<string> GetStateAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preference = await response.Content.ReadFromJsonAsync<NavigationPreferenceResponse>();
        Assert.NotNull(preference);
        return preference.State;
    }

    private static Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client,
        HttpMethod method,
        object content) =>
        SendJsonAsync(client, method, Path, content);

    private static async Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object content)
    {
        var csrfToken = await GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(content),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> SendRawAsync(HttpClient client, string json) =>
        SendRawAsync(client, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

    private static async Task<HttpResponseMessage> SendRawAsync(HttpClient client, HttpContent content)
    {
        var csrfToken = await GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, Path)
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken);
        return await client.SendAsync(request);
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var csrfToken = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(csrfToken);
        return csrfToken.RequestToken;
    }

    private sealed record CsrfTokenResponse(string RequestToken);

    private sealed record NavigationPreferenceResponse(string State);

    private sealed record ProblemBody(string? Title, string? Detail);
}

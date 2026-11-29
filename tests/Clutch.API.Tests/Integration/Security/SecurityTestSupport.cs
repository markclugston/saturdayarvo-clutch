using System.Net;
using System.Net.Http.Json;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Security;

internal static class SecurityTestSupport
{
    public const string AddressHeader = "X-Test-Remote-Address";
    public const string Password = "Test-only!Password-123";

    /// <summary>
    /// A host whose requests take their client address from <see cref="AddressHeader"/>, so tests
    /// can send from distinct sources, with the given configuration on top of the fixture's.
    /// </summary>
    public static WebApplicationFactory<Program> Factory(
        SqlServerFixture fixture,
        IDictionary<string, string?> settings,
        Action<IServiceCollection>? services = null) =>
        fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(settings));
            builder.ConfigureServices(collection =>
            {
                collection.AddTransient<IStartupFilter, RemoteAddressStartupFilter>();
                services?.Invoke(collection);
            });
        });

    public static HttpClient Client(WebApplicationFactory<Program> factory, string address)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true,
        });
        client.DefaultRequestHeaders.Add(AddressHeader, address);
        return client;
    }

    public static async Task<HttpResponseMessage> PostJsonAsync(
        HttpClient client,
        string path,
        object body)
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var token = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenDto>();
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("X-CSRF-TOKEN", token!.RequestToken);
        return await client.SendAsync(request);
    }

    public static async Task<string> RegisterAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        using var response = await PostJsonAsync(
            client,
            "/api/security/register",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return email;
    }

    public static string UniqueAddress() =>
        $"10.{Random.Shared.Next(256)}.{Random.Shared.Next(256)}.{Random.Shared.Next(1, 255)}";

    public sealed record CsrfTokenDto(string RequestToken);

    private sealed class RemoteAddressStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                app.Use(async (context, nextMiddleware) =>
                {
                    if (context.Request.Headers.TryGetValue(AddressHeader, out var value)
                        && IPAddress.TryParse(value.ToString(), out var address))
                    {
                        context.Connection.RemoteIpAddress = address;
                    }

                    await nextMiddleware();
                });
                next(app);
            };
    }
}

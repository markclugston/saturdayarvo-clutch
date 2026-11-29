using System.Net;
using System.Net.Http.Json;
using System.Text;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Security;

[Collection(SqlServerCollection.Name)]
public sealed class RequestBodyLimitTests(SqlServerFixture fixture)
{
    private const int SecurityLimit = 4 * 1024;
    private const int SmallJsonLimit = 16 * 1024;

    public static TheoryData<string, string, int> LimitedEndpoints => new()
    {
        { "POST", "/api/security/login", SecurityLimit },
        { "POST", "/api/security/register", SecurityLimit },
        { "POST", "/api/accounts", SmallJsonLimit },
        { "PATCH", "/api/accounts/{account}", SmallJsonLimit },
        { "POST", "/api/category-nodes", SmallJsonLimit },
        { "PATCH", "/api/category-nodes/{random}", SmallJsonLimit },
        { "POST", "/api/accounts/{account}/available-balances", SmallJsonLimit },
        { "PUT", "/api/admin/import-limits", SmallJsonLimit },
        { "POST", "/api/import-reviews/{random}/confirm", SmallJsonLimit },
    };

    [Theory]
    [MemberData(nameof(LimitedEndpoints))]
    [Trait("Category", "SqlServer")]
    public async Task A_body_over_the_limit_is_413_whether_or_not_its_length_is_declared(
        string method,
        string template,
        int limit)
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Body limit account");
        var path = template
            .Replace("{account}", accountId.ToString())
            .Replace("{random}", Guid.NewGuid().ToString());
        var body = Padded("""{"description":"Renamed","currencyCode":"AUD"}""", limit + 1);

        using var declared = await SendAsync(client, method, path, body, declareLength: true);
        using var undeclared = await SendAsync(client, method, path, body, declareLength: false);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, declared.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, undeclared.StatusCode);
        var problem = await declared.Content.ReadFromJsonAsync<Shared.ProblemDto>();
        Assert.Equal("The request is too large.", problem!.Title);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = await db.Accounts.AsNoTracking().SingleAsync(candidate => candidate.Id == accountId);
        Assert.Equal("Body limit account", account.Description);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_body_exactly_at_the_limit_is_accepted()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Before rename");

        using var renamed = await SendAsync(
            client,
            "PATCH",
            $"/api/accounts/{accountId}",
            Padded("""{"description":"After rename"}""", SmallJsonLimit),
            declareLength: false);
        using var created = await SendAsync(
            client,
            "POST",
            "/api/accounts",
            Padded("""{"description":"At the limit","currencyCode":"AUD"}""", SmallJsonLimit),
            declareLength: true);
        var email = $"{Guid.NewGuid():N}@example.test";
        using var registered = await SendAsync(
            client,
            "POST",
            "/api/security/register",
            Padded($$"""{"email":"{{email}}","password":"{{SecurityTestSupport.Password}}"}""", SecurityLimit),
            declareLength: true);

        Assert.True(renamed.IsSuccessStatusCode, renamed.StatusCode.ToString());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
    }

    // Valid JSON of exactly `length` bytes: the object followed by whitespace.
    private static byte[] Padded(string json, int length)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        Assert.True(bytes.Length <= length);
        var padded = new byte[length];
        Array.Fill(padded, (byte)' ');
        bytes.CopyTo(padded, 0);
        return padded;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string method,
        string path,
        byte[] body,
        bool declareLength)
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        var token = await tokenResponse.Content.ReadFromJsonAsync<SecurityTestSupport.CsrfTokenDto>();
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = declareLength
                ? new ByteArrayContent(body)
                : new StreamContent(new UnknownLengthStream(body)),
        };
        request.Content.Headers.ContentType = new("application/json");
        request.Headers.Add("X-CSRF-TOKEN", token!.RequestToken);
        return await client.SendAsync(request);
    }

    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}

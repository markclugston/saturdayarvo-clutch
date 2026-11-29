using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Tests.Integration.Accounts;
using Clutch.API.Tests.Integration.Imports;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Clutch.API.Tests.Integration.Admin;

[Collection(SqlServerCollection.Name)]
public sealed class ImportLimitSettingsTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Admin_can_update_shared_limits_and_updates_are_enforced_immediately()
    {
        using var client = CreateClient();
        var email = await RegisterAsync(client);
        await GrantAdministratorRoleAsync(email);
        await SignInAsync(client, email);

        using var defaultsResponse = await client.GetAsync("/api/admin/import-limits");
        Assert.Equal(HttpStatusCode.OK, defaultsResponse.StatusCode);
        var defaults = await defaultsResponse.Content.ReadFromJsonAsync<ImportLimits>();
        Assert.Equal(ImportLimits.Default, defaults);

        using var invalidResponse = await SendJsonAsync(
            client,
            HttpMethod.Put,
            "/api/admin/import-limits",
            new
            {
                maxFileSizeBytes = ImportLimits.Default.MaxFileSizeBytes,
                maxRowsPerImport = 0,
                maxImportAttemptsPerUserPerMinute =
                    ImportLimits.Default.MaxImportAttemptsPerUserPerMinute,
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        using var afterInvalidResponse = await client.GetAsync("/api/admin/import-limits");
        var afterInvalid = await afterInvalidResponse.Content.ReadFromJsonAsync<ImportLimits>();
        Assert.Equal(ImportLimits.Default, afterInvalid);

        using var updatedResponse = await SendJsonAsync(
            client,
            HttpMethod.Put,
            "/api/admin/import-limits",
            new
            {
                maxFileSizeBytes = 1,
                maxRowsPerImport = 1,
                maxImportAttemptsPerUserPerMinute = 6,
            });
        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        var updatedLimits = await updatedResponse.Content.ReadFromJsonAsync<ImportLimits>();
        Assert.Equal(new ImportLimits(1, 1, 6), updatedLimits);

        try
        {
            var accountId = await CreateAccountAsync(client);
            using var reviewResponse = await CreateReviewAsync(client, accountId);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, reviewResponse.StatusCode);

            using var rowLimitResponse = await SendJsonAsync(
                client,
                HttpMethod.Put,
                "/api/admin/import-limits",
                new
                {
                    maxFileSizeBytes = ImportLimits.Default.MaxFileSizeBytes,
                    maxRowsPerImport = 1,
                    maxImportAttemptsPerUserPerMinute =
                        ImportLimits.Default.MaxImportAttemptsPerUserPerMinute,
                });
            Assert.Equal(HttpStatusCode.OK, rowLimitResponse.StatusCode);

            using var rowLimitReviewResponse = await CreateReviewAsync(client, accountId);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, rowLimitReviewResponse.StatusCode);

            using var transactionsResponse = await client.GetAsync(
                $"/api/accounts/{accountId}/transactions");
            var transactions = await transactionsResponse.Content
                .ReadFromJsonAsync<TransactionPage>();
            Assert.NotNull(transactions);
            Assert.Empty(transactions.Items);
        }
        finally
        {
            using var restoreResponse = await SendJsonAsync(
                client,
                HttpMethod.Put,
                "/api/admin/import-limits",
                ImportLimits.Default);
            Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Non_administrator_cannot_view_or_change_import_limits()
    {
        using var client = CreateClient();
        var email = await RegisterAsync(client);
        await SignInAsync(client, email);

        using var getResponse = await client.GetAsync("/api/admin/import-limits");
        Assert.Equal(HttpStatusCode.Forbidden, getResponse.StatusCode);

        using var updateResponse = await SendJsonAsync(
            client,
            HttpMethod.Put,
            "/api/admin/import-limits",
            ImportLimits.Default);
        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
    }

    private const string NotAWholeNumber = "Value must be a whole number from 1 to 2147483647.";
    private const string NotPositive = "Value must be positive.";

    private static readonly string[] ErrorKeys =
    [
        "MaxFileSizeBytes",
        "MaxRowsPerImport",
        "MaxImportAttemptsPerUserPerMinute",
    ];

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("0", NotPositive)]
    [InlineData("-1", NotPositive)]
    [InlineData("-2147483648", NotPositive)]
    [InlineData(null, NotAWholeNumber)]
    [InlineData("null", NotAWholeNumber)]
    [InlineData("\"5\"", NotAWholeNumber)]
    [InlineData("\"abc\"", NotAWholeNumber)]
    [InlineData("true", NotAWholeNumber)]
    [InlineData("[5]", NotAWholeNumber)]
    [InlineData("{}", NotAWholeNumber)]
    [InlineData("12.5", NotAWholeNumber)]
    [InlineData("1.0", NotAWholeNumber)]
    [InlineData("2147483648", NotAWholeNumber)]
    [InlineData("-2147483649", NotAWholeNumber)]
    [InlineData("1e400", NotAWholeNumber)]
    public async Task Each_invalid_value_is_rejected_by_field_name_and_nothing_is_saved(
        string? value,
        string message)
    {
        using var client = await CreateAdministratorClientAsync();
        var before = await GetLimitsAsync(client);

        foreach (var invalidKey in ErrorKeys)
        {
            // A null `value` leaves the property out of the body altogether.
            var properties = ErrorKeys
                .Where(key => key != invalidKey || value is not null)
                .Select(key => $"\"{JsonNamingPolicy.CamelCase.ConvertName(key)}\":" +
                    (key == invalidKey ? value : "7"));

            using var response = await PutRawAsync(client, $"{{{string.Join(',', properties)}}}");

            var errors = await ReadErrorsAsync(response);
            var error = Assert.Single(errors);
            Assert.Equal(invalidKey, error.Key);
            Assert.Equal([message], error.Value);
        }

        Assert.Equal(before, await GetLimitsAsync(client));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Every_failing_field_is_named_in_one_response()
    {
        using var client = await CreateAdministratorClientAsync();
        var before = await GetLimitsAsync(client);

        using var response = await PutRawAsync(
            client,
            """{"maxFileSizeBytes":0,"maxRowsPerImport":"many","maxImportAttemptsPerUserPerMinute":7}""");

        var errors = await ReadErrorsAsync(response);
        Assert.Equal(2, errors.Count);
        Assert.Equal([NotPositive], errors["MaxFileSizeBytes"]);
        Assert.Equal([NotAWholeNumber], errors["MaxRowsPerImport"]);
        Assert.Equal(before, await GetLimitsAsync(client));
    }

    public static TheoryData<string, string> UnreadableBodies()
    {
        const string valid =
            """{"maxFileSizeBytes":7,"maxRowsPerImport":7,"maxImportAttemptsPerUserPerMinute":7}""";
        return new TheoryData<string, string>
        {
            { "", "application/json" },
            { "{", "application/json" },
            { "not json", "application/json" },
            { "[7,7,7]", "application/json" },
            { "7", "application/json" },
            { "null", "application/json" },
            { valid, "text/plain" },
            // Valid JSON, but past the 1 KiB the endpoint reads.
            { valid + new string(' ', 1025 - valid.Length), "application/json" },
        };
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(UnreadableBodies))]
    public async Task An_unreadable_body_fails_every_field_and_nothing_is_saved(
        string body,
        string contentType)
    {
        using var client = await CreateAdministratorClientAsync();
        var before = await GetLimitsAsync(client);

        using var response = await PutRawAsync(client, body, contentType);

        var errors = await ReadErrorsAsync(response);
        Assert.Equal(ErrorKeys.Order(), errors.Keys.Order());
        Assert.All(errors.Values, messages => Assert.Equal([NotAWholeNumber], messages));
        Assert.Equal(before, await GetLimitsAsync(client));
    }

    public static TheoryData<byte[]> UndecodableNames()
    {
        const string rest =
            "\":1,\"maxFileSizeBytes\":7,\"maxRowsPerImport\":7,\"maxImportAttemptsPerUserPerMinute\":7}";
        // An escaped surrogate with no partner, and a byte that is never valid in UTF-8.
        var loneSurrogate = Encoding.UTF8.GetBytes("{\"\\uD800" + rest);
        byte[] invalidByte = [.. "{\""u8, 0xFF, .. Encoding.UTF8.GetBytes(rest)];
        return new TheoryData<byte[]> { loneSurrogate, invalidByte };
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(UndecodableNames))]
    public async Task A_property_name_that_is_not_text_makes_the_body_unreadable(byte[] body)
    {
        using var client = await CreateAdministratorClientAsync();
        var before = await GetLimitsAsync(client);
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");

        using var response = await SendAsync(client, HttpMethod.Put, "/api/admin/import-limits", content);

        var errors = await ReadErrorsAsync(response);
        Assert.Equal(ErrorKeys.Order(), errors.Keys.Order());
        Assert.All(errors.Values, messages => Assert.Equal([NotAWholeNumber], messages));
        Assert.Equal(before, await GetLimitsAsync(client));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_valid_update_matches_property_names_in_any_case_up_to_the_size_limit()
    {
        using var client = await CreateAdministratorClientAsync();
        const string body =
            """{"MAXFILESIZEBYTES":2147483647,"MaxRowsPerImport":2,"maximportattemptsperuserperminute":3}""";

        try
        {
            using var response = await PutRawAsync(client, body + new string(' ', 1024 - body.Length));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var expected = new ImportLimits(int.MaxValue, 2, 3);
            Assert.Equal(expected, await response.Content.ReadFromJsonAsync<ImportLimits>());
            Assert.Equal(expected, await GetLimitsAsync(client));
        }
        finally
        {
            using var restoreResponse = await SendJsonAsync(
                client,
                HttpMethod.Put,
                "/api/admin/import-limits",
                ImportLimits.Default);
            Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);
        }
    }

    private async Task<HttpClient> CreateAdministratorClientAsync()
    {
        var client = CreateClient();
        var email = await RegisterAsync(client);
        await GrantAdministratorRoleAsync(email);
        await SignInAsync(client, email);
        return client;
    }

    private static async Task<ImportLimits?> GetLimitsAsync(HttpClient client) =>
        await client.GetFromJsonAsync<ImportLimits>("/api/admin/import-limits");

    private static Task<HttpResponseMessage> PutRawAsync(
        HttpClient client,
        string body,
        string contentType = "application/json") =>
        SendAsync(
            client,
            HttpMethod.Put,
            "/api/admin/import-limits",
            new StringContent(body, Encoding.UTF8, contentType));

    /// <summary>Asserts the contract 400 and returns its field errors.</summary>
    private static async Task<Dictionary<string, string[]>> ReadErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        // No parser or type detail leaks out (SEC-004).
        Assert.DoesNotContain("Exception", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("System.", text, StringComparison.Ordinal);

        using var problem = JsonDocument.Parse(text);
        Assert.Equal("The import limits are invalid.", problem.RootElement.GetProperty("title").GetString());
        Assert.Equal(
            "Provide positive values for all import limits.",
            problem.RootElement.GetProperty("detail").GetString());
        return problem.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private HttpClient CreateClient() =>
        fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

    private static async Task<string> RegisterAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        using var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/security/register",
            new { email, password = "Test-only!Password-123" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return email;
    }

    private async Task GrantAdministratorRoleAsync(string email)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roleManager.RoleExistsAsync(AdminBootstrapper.AdministratorRole))
        {
            var roleResult = await roleManager.CreateAsync(
                new IdentityRole(AdminBootstrapper.AdministratorRole));
            Assert.True(roleResult.Succeeded);
        }

        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);
        var result = await userManager.AddToRoleAsync(user, AdminBootstrapper.AdministratorRole);
        Assert.True(result.Succeeded);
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

    private static async Task<Guid> CreateAccountAsync(HttpClient client)
    {
        using var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/accounts",
            new { description = "Everyday account", currencyCode = "AUD" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var account = await response.Content.ReadFromJsonAsync<AccountResponse>();
        Assert.NotNull(account);
        return account.Id;
    }

    private async Task<HttpResponseMessage> CreateReviewAsync(
        HttpClient client,
        Guid accountId)
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var csrfToken = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(csrfToken);

        using var content = new MultipartFormDataContent();
        var csv = "Date,Description,Amount\n2025-01-15,Market,12.34\n2025-01-16,Meal,9.00";
        content.Add(
            new ByteArrayContent(Encoding.UTF8.GetBytes(csv)),
            "file",
            "transactions.csv");
        var mapping = new ImportMapping(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.Signed,
            SignedAmountColumn: 2,
            IncomingSign: IncomingSign.Positive,
            NumberFormat: "dot-decimal-comma-grouping");
        content.Add(
            new StringContent((await CsvFileConfigurationSeed.ForAccountAsync(fixture, accountId, mapping))
                .ToString()),
            "configurationId");

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/import-reviews")
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken.RequestToken);
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? content) =>
        SendAsync(client, method, path, content is null ? null : JsonContent.Create(content));

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        HttpContent? content)
    {
        using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
        tokenResponse.EnsureSuccessStatusCode();
        var csrfToken = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.NotNull(csrfToken);

        using var request = new HttpRequestMessage(method, path)
        {
            Content = content,
        };
        request.Headers.Add("X-CSRF-TOKEN", csrfToken.RequestToken);
        return await client.SendAsync(request);
    }

    private sealed record CsrfTokenResponse(string RequestToken);

    private sealed record AccountResponse(Guid Id);

    private sealed record TransactionPage(TransactionResponse[] Items);

    private sealed record TransactionResponse(
        Guid Id,
        DateOnly TransactionDate,
        string Description,
        string Amount,
        string Direction);
}

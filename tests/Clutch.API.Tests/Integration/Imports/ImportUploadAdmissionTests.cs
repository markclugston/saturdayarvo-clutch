using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Imports;

[Collection(SqlServerCollection.Name)]
public sealed class ImportUploadAdmissionTests(SqlServerFixture fixture)
{
    // Far more than the server buffers on its own before the endpoint reads the body.
    private const long LargeUploadBytes = 20L * 1024 * 1024;
    private const long BarelyReadBytes = 1024 * 1024;

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_upload_to_another_users_account_is_refused_before_the_file_is_read()
    {
        using var owner = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(owner, "Someone else's account");
        using var intruder = await Shared.SignedInClientAsync(fixture.Factory);
        var intruderId = await UserIdAsync(intruder);
        var body = new CountingStream(LargeUploadBytes);

        using var response = await PostAsync(intruder, accountId, Declared(body));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(body.BytesRead < BarelyReadBytes, $"{body.BytesRead} bytes were read.");
        Assert.Equal(0, await AttemptsAsync(intruderId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_upload_over_the_attempt_limit_is_refused_and_audited_before_the_file_is_read()
    {
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.Replace(ServiceDescriptor.Scoped<IImportAttemptLimiter, RefuseImportAttempts>())));
        using var client = await Shared.SignedInClientAsync(factory);
        var accountId = await Shared.CreateAccountAsync(client, "Rate limited upload");
        var body = new CountingStream(LargeUploadBytes);

        using var response = await PostAsync(client, accountId, Declared(body));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(["RateLimitExceeded"], (await ErrorsAsync(response))["code"]);
        Assert.True(body.BytesRead < BarelyReadBytes, $"{body.BytesRead} bytes were read.");
        Assert.Equal(1, await AuditsAsync("RateLimitExceeded", "Rate limited upload"));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_declared_upload_over_the_size_limit_is_refused_and_audited_before_the_file_is_read()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Declared oversize upload");
        var userId = await UserIdAsync(client);
        var body = new CountingStream(await MaximumUploadBytesAsync() + 1);

        using var response = await PostAsync(client, accountId, Declared(body));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.Equal(["FileSizeLimitExceeded"], errors["code"]);
        Assert.NotEmpty(errors["file"]);
        Assert.True(body.BytesRead < BarelyReadBytes, $"{body.BytesRead} bytes were read.");
        Assert.Equal(1, await AuditsAsync("FileSizeLimitExceeded", "Declared oversize upload"));
        Assert.Equal(1, await AttemptsAsync(userId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_undeclared_upload_is_cut_off_at_the_size_limit()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Undeclared oversize upload");
        var maximum = await MaximumUploadBytesAsync();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(new byte[maximum + 1]), "file", "transactions.csv");
        var bytes = await form.ReadAsByteArrayAsync();
        var body = new CountingStream(bytes);
        using var content = new StreamContent(body);
        content.Headers.ContentType = form.Headers.ContentType;

        using var response = await PostAsync(client, accountId, content);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(["FileSizeLimitExceeded"], (await ErrorsAsync(response))["code"]);
        Assert.True(body.BytesRead <= maximum + 64 * 1024, $"{body.BytesRead} bytes were read.");
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_admitted_upload_counts_one_attempt()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "Admitted upload");
        var userId = await UserIdAsync(client);
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("Date,Description,Amount\n"u8.ToArray()), "file", "transactions.csv");

        // No configuration is selected, so the request is invalid once read.
        using var response = await PostAsync(client, accountId, form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, await AttemptsAsync(userId));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task An_upload_without_the_antiforgery_header_is_refused_before_the_file_is_read()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);
        var accountId = await Shared.CreateAccountAsync(client, "No header upload");
        var userId = await UserIdAsync(client);
        var body = new CountingStream(LargeUploadBytes);

        using var response = await PostAsync(client, accountId, Declared(body), withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Shared.ProblemDto>();
        Assert.Equal("A valid anti-forgery token is required.", problem!.Title);
        Assert.True(body.BytesRead < BarelyReadBytes, $"{body.BytesRead} bytes were read.");
        Assert.Equal(0, await AttemptsAsync(userId));
    }

    private static StreamContent Declared(CountingStream body)
    {
        var content = new StreamContent(body);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=upload");
        content.Headers.ContentLength = body.Length;
        return content;
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid accountId,
        HttpContent content,
        bool withCsrf = true)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/accounts/{accountId}/import-reviews")
        {
            Content = content,
        };
        if (withCsrf)
        {
            using var tokenResponse = await client.GetAsync("/api/security/csrf-token");
            var token = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>();
            request.Headers.Add("X-CSRF-TOKEN", token.GetProperty("requestToken").GetString());
        }

        return await client.SendAsync(request);
    }

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return problem.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private static async Task<string> UserIdAsync(HttpClient client)
    {
        var session = await client.GetFromJsonAsync<JsonElement>("/api/security/session");
        return session.GetProperty("id").GetString()!;
    }

    private async Task<long> MaximumUploadBytesAsync()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var limit = await db.ImportLimitSettings
            .Select(settings => (long?)settings.MaxFileSizeBytes)
            .SingleOrDefaultAsync() ?? ImportLimits.Default.MaxFileSizeBytes;
        return limit + ImportReviewService.UploadFormAllowanceBytes;
    }

    private async Task<int> AttemptsAsync(string userId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ImportRateWindows
            .Where(window => window.UserId == userId)
            .SumAsync(window => (int?)window.AttemptCount) ?? 0;
    }

    private async Task<int> AuditsAsync(string eventCode, string accountDescription)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Audits.CountAsync(audit =>
            audit.EventCode == eventCode && audit.Description.Contains(accountDescription));
    }

    private sealed class RefuseImportAttempts : IImportAttemptLimiter
    {
        public Task<bool> TryConsumeAsync(
            string userId,
            int maxAttemptsPerUserPerMinute,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    // A non-seekable body that records how much of it the server read.
    private sealed class CountingStream : Stream
    {
        private readonly byte[]? _data;
        private readonly long _length;
        private long _read;

        public CountingStream(long length) => _length = length;

        public CountingStream(byte[] data)
        {
            _data = data;
            _length = data.Length;
        }

        public long BytesRead => Interlocked.Read(ref _read);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => _length;

        public override long Position
        {
            get => BytesRead;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var position = BytesRead;
            var available = (int)Math.Min(count, _length - position);
            if (available <= 0)
            {
                return 0;
            }

            if (_data is null)
            {
                Array.Clear(buffer, offset, available);
            }
            else
            {
                Array.Copy(_data, position, buffer, offset, available);
            }

            Interlocked.Add(ref _read, available);
            return available;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

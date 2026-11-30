using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clutch.API.Domain.Imports;
using Clutch.API.Infrastructure.Persistence;
using Clutch.API.Infrastructure.Persistence.Entities;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Imports;

// specs/039-close-remaining-gaps/contracts/validation-errors.md "GET /api/import-limits/upload".
[Collection(SqlServerCollection.Name)]
public sealed class ImportFileSizeLimitTests(SqlServerFixture fixture)
{
    private const string Path = "/api/import-limits/upload";

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_signed_out_caller_is_refused()
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_user_reads_only_the_current_upload_limits_including_changed_ones()
    {
        using var client = await Shared.SignedInClientAsync(fixture.Factory);

        try
        {
            await SaveLimitsAsync(ImportLimits.Default);
            await AssertUploadLimitsAsync(client, ImportLimits.Default);

            // As an administrator's change would be stored.
            await SaveLimitsAsync(new ImportLimits(1_000, 7, 8));
            await AssertUploadLimitsAsync(client, new ImportLimits(1_000, 7, 8));

            // The attempt limit stays administrator-only.
            using var all = await client.GetAsync("/api/admin/import-limits");
            Assert.Equal(HttpStatusCode.Forbidden, all.StatusCode);
        }
        finally
        {
            await SaveLimitsAsync(ImportLimits.Default);
        }
    }

    private static async Task AssertUploadLimitsAsync(HttpClient client, ImportLimits expected)
    {
        using var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            [
                ("maxFileSizeBytes", expected.MaxFileSizeBytes),
                ("maxRowsPerImport", expected.MaxRowsPerImport),
            ],
            body.EnumerateObject().Select(property => (property.Name, property.Value.GetInt32())));
    }

    private async Task SaveLimitsAsync(ImportLimits limits)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = await db.ImportLimitSettings.SingleOrDefaultAsync(item => item.Id == 1);
        if (settings is null)
        {
            db.ImportLimitSettings.Add(ImportLimitSettings.Create(limits, "test", DateTimeOffset.UtcNow));
        }
        else
        {
            settings.Update(limits, "test", DateTimeOffset.UtcNow);
        }

        await db.SaveChangesAsync();
    }
}

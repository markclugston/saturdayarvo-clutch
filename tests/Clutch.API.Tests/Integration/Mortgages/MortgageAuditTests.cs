using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Mortgages;

[Collection(SqlServerCollection.Name)]
public sealed class MortgageAuditTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Each_first_save_and_resave_writes_exactly_one_audit_row_without_amounts()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var description = $"Audit {tag}";
        var accountId = await CreateAccountAsync(client, description);
        await SaveAsync(client, accountId, Body(openingBalance: 123456.78m, version: 0));
        await SaveAsync(client, accountId, Body(openingBalance: 123456.78m, version: 1));

        var audits = (await AuditsAsync(fixture, tag)).OrderBy(audit => audit.EventCode).ToList();

        Assert.Equal(["MortgageCreate", "MortgageUpdate"], audits.Select(audit => audit.EventCode));
        Assert.Contains(audits, audit => audit.Description == $"Mortgage details of account {description} were created.");
        Assert.Contains(audits, audit => audit.Description == $"Mortgage details of account {description} were updated.");
        Assert.All(audits, audit =>
        {
            Assert.DoesNotContain("123456", audit.Description);
            Assert.DoesNotContain("5.25", audit.Description);
        });
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Rejected_writes_leave_no_audit_row()
    {
        using var client = await SignedInClientAsync(fixture.Factory);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var accountId = await CreateAccountAsync(client, $"Quiet {tag}");
        await SaveAsync(client, accountId, Body(version: 0));
        using var invalid = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), Body(duration: 0, version: 1));
        using var stale = await SendAsync(client, HttpMethod.Put, MortgagePath(accountId), Body(version: 9));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Single(await AuditsAsync(fixture, tag));
    }
}

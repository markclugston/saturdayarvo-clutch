using System.Net;
using System.Net.Http.Json;
using Clutch.API.Application.Categorisation;
using Clutch.API.Tests.Integration.Accounts;
using Clutch.API.Tests.Integration.Categorisation;
using static Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Budget;

[Collection(SqlServerCollection.Name)]
public sealed class RelearnEndpointTests(SqlServerFixture fixture)
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task The_relearn_endpoints_report_start_cancel_and_nothing_to_cancel()
    {
        using var user = await EngineUser.CreateAsync(fixture);

        using var none = await user.Client.GetAsync("/api/budget-review/relearn");
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
        using var noCancel = await SendAsync(user.Client, HttpMethod.Post, "/api/budget-review/relearn/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, noCancel.StatusCode);
        using var noCsrf = await SendAsync(user.Client, HttpMethod.Post, "/api/budget-review/relearn", null, withCsrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);

        using var start = await SendAsync(user.Client, HttpMethod.Post, "/api/budget-review/relearn", null);
        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        var body = await start.Content.ReadFromJsonAsync<RelearnStatus>();
        Assert.Equal("Waiting", body!.State);
        using var get = await user.Client.GetAsync("/api/budget-review/relearn");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var cancelNoCsrf = await SendAsync(
            user.Client, HttpMethod.Post, "/api/budget-review/relearn/cancel", null, withCsrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, cancelNoCsrf.StatusCode);
        using var still = await user.Client.GetAsync("/api/budget-review/relearn");
        Assert.Equal("Waiting", (await still.Content.ReadFromJsonAsync<RelearnStatus>())!.State);
        using var cancel = await SendAsync(user.Client, HttpMethod.Post, "/api/budget-review/relearn/cancel", null);
        Assert.Equal(HttpStatusCode.Accepted, cancel.StatusCode);

        using var other = await EngineUser.CreateAsync(fixture);
        using var theirs = await other.Client.GetAsync("/api/budget-review/relearn");
        Assert.Equal(HttpStatusCode.NoContent, theirs.StatusCode);

        using var anonymous = fixture.Factory.CreateClient();
        using var denied = await anonymous.GetAsync("/api/budget-review/relearn");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        foreach (var path in new[] { "/api/budget-review/relearn", "/api/budget-review/relearn/cancel" })
        {
            using var refused = await SendAsync(anonymous, HttpMethod.Post, path, null, withCsrf: false);
            Assert.True((int)refused.StatusCode is 400 or 401, $"{path}: {refused.StatusCode}");
        }
    }
}

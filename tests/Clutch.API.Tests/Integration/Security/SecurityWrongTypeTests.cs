using System.Net;
using Clutch.API.Tests.Integration.Accounts;
using static Clutch.API.Tests.Integration.WrongTypeTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Security;

[Collection(SqlServerCollection.Name)]
public sealed class SecurityWrongTypeTests(SqlServerFixture fixture)
{
    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"email":5,"password":"Test-only!Password-123"}""", "email")]
    [InlineData("""{"email":"typed@example.test","password":true}""", "password")]
    public async Task Registration_names_a_wrong_typed_value(string json, string field)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await SendRawAsync(client, HttpMethod.Post, "/api/security/register", json);

        await AssertWrongTypesAsync(response, (field, Text));
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Registration_names_every_wrong_typed_value()
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await SendRawAsync(
            client,
            HttpMethod.Post,
            "/api/security/register",
            """{"email":[],"password":{}}""");

        await AssertWrongTypesAsync(response, ("email", Text), ("password", Text));
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData("""{"email":5,"password":"Test-only!Password-123"}""")]
    [InlineData("""{"email":"typed@example.test","password":true}""")]
    [InlineData("""{"email":[],"password":{}}""")]
    [InlineData("{}")]
    public async Task Sign_in_gives_its_usual_failure_for_a_wrong_typed_value(string json)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await SendRawAsync(client, HttpMethod.Post, "/api/security/login", json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await Shared.ProblemAsync(response);
        Assert.Equal("The sign-in details are invalid.", problem.Title);
        Assert.Null(problem.Errors);
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [MemberData(nameof(MalformedBodies), MemberType = typeof(Integration.WrongTypeTestSupport))]
    public async Task A_malformed_body_gets_a_generic_400(string json)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var register = await SendRawAsync(client, HttpMethod.Post, "/api/security/register", json);
        using var signIn = await SendRawAsync(client, HttpMethod.Post, "/api/security/login", json);

        await AssertMalformedAsync(register);
        await AssertMalformedAsync(signIn);
    }
}

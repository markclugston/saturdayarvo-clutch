using System.Net;
using Clutch.API.Infrastructure.Identity;
using Clutch.API.Tests.Integration.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static Clutch.API.Tests.Integration.Security.SecurityTestSupport;
using Shared = Clutch.API.Tests.Integration.Mortgages.MortgageTestSupport;

namespace Clutch.API.Tests.Integration.Security;

// specs/039-close-remaining-gaps/contracts/validation-errors.md "POST /api/security/login".
[Collection(SqlServerCollection.Name)]
public sealed class SignInValidationTests(SqlServerFixture fixture)
{
    private const string Title = "The sign-in details are invalid.";
    private const string EmailMessage = "Enter a valid email address of up to 256 characters.";

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("o'brien@example.com")]
    public async Task An_invalid_email_is_named_without_being_repeated(string? email)
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await SignInAsync(client, email, Password);

        var errors = await ReadErrorsAsync(response);
        var error = Assert.Single(errors);
        Assert.Equal("email", error.Key);
        Assert.Equal([EmailMessage], error.Value);
        if (!string.IsNullOrEmpty(email))
        {
            Assert.DoesNotContain(email, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Category", "SqlServer")]
    [InlineData(null, 0, "Enter your password.")]
    [InlineData(" ", 3, "Enter your password.")]
    [InlineData("p", 257, "Use at most 256 characters.")]
    public async Task A_blank_or_overlong_password_is_named(string? character, int length, string expected)
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var password = character is null ? null : new string(character[0], length);

        using var response = await SignInAsync(client, "someone@example.test", password);

        var errors = await ReadErrorsAsync(response);
        var error = Assert.Single(errors);
        Assert.Equal("password", error.Key);
        Assert.Equal([expected], error.Value);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Both_fields_are_named_in_one_response()
    {
        using var client = Shared.CreateClient(fixture.Factory);

        using var response = await PostJsonAsync(client, "/api/security/login", new { email = "user" });

        var errors = await ReadErrorsAsync(response);
        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Equal(["Enter your password."], errors["password"]);
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task Wrong_unknown_and_locked_out_credentials_answer_alike()
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var email = await RegisterAsync(client);

        using var unknown = await SignInAsync(client, $"{Guid.NewGuid():N}@example.test", Password);
        // Registration password rules do not apply to a password being tried.
        using var wrong = await SignInAsync(client, email, "wrong");
        await LockOutAsync(email);
        using var lockedOut = await SignInAsync(client, email, Password);

        foreach (var response in new[] { unknown, wrong, lockedOut })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var problem = await Shared.ProblemAsync(response);
            Assert.Equal(Title, problem.Title);
            Assert.Null(problem.Errors);
        }
    }

    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task A_refused_input_counts_nothing_against_the_account()
    {
        using var client = Shared.CreateClient(fixture.Factory);
        var email = await RegisterAsync(client);

        using var refused = await SignInAsync(client, email, new string('p', 257));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.Equal(0, await users.GetAccessFailedCountAsync(user!));
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string? email, string? password) =>
        PostJsonAsync(client, "/api/security/login", new { email, password });

    private async Task LockOutAsync(string email)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        var result = await users.SetLockoutEndDateAsync(user!, DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.True(result.Succeeded);
    }

    private static async Task<Dictionary<string, string[]>> ReadErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Shared.ProblemAsync(response);
        Assert.Equal(Title, problem.Title);
        return problem.Errors!;
    }
}

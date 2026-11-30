using Clutch.API.Application.Security;
using Microsoft.AspNetCore.Identity;

namespace Clutch.API.Tests.Unit.Security;

// specs/039-close-remaining-gaps/contracts/validation-errors.md "POST /api/security/login".
public sealed class SignInValidatorTests
{
    private const string EmailMessage = "Enter a valid email address of up to 256 characters.";

    private static readonly IdentityOptions Options = new();

    // The browser copy of the rules runs the same samples (signInValidation.test.ts).
    private static readonly Sample[] Samples = ParitySamples.Read<Sample[]>("signInSamples.json");

    [Fact]
    public void Sign_in_rules_agree_with_the_shared_samples()
    {
        Assert.NotEmpty(Samples);
        Assert.All(Samples, sample =>
        {
            var errors = SignInValidator.Validate(sample.Email, sample.Password, Options);

            // Server messages end with a full stop.
            Assert.Equal(
                sample.Errors.OrderBy(error => error.Key).Select(error => (error.Key, error.Value + ".")),
                errors.OrderBy(error => error.Key).Select(error => (error.Key, Assert.Single(error.Value))));
        });
    }

    [Fact]
    public void Email_and_password_are_limited_to_256_characters()
    {
        var longest = new string('a', 244) + "@example.com";
        var password = new string('p', 256);

        Assert.Empty(SignInValidator.Validate(longest, password, Options));
        var errors = SignInValidator.Validate("a" + longest, password + "p", Options);

        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Equal(["Use at most 256 characters."], errors["password"]);
    }

    [Fact]
    public void Missing_values_name_both_fields()
    {
        var errors = SignInValidator.Validate(null, null, Options);

        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Equal(["Enter your password."], errors["password"]);
    }

    private sealed record Sample(string Email, string Password, Dictionary<string, string> Errors);
}

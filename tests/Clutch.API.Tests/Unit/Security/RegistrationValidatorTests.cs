using Clutch.API.Application.Security;
using Clutch.API.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Clutch.API.Tests.Unit.Security;

// specs/038-close-validation-gaps/contracts/validation-errors.md "Registration".
public sealed class RegistrationValidatorTests
{
    private const string Email = "user@example.com";
    private const string Password = "Test-only!Password-123";
    private const string EmailMessage = "Enter a valid email address of up to 256 characters.";

    private static readonly IdentityOptions Configured = ConfiguredOptions();

    // The browser copy of the rules runs the same samples (registrationValidation.test.ts).
    private static readonly Samples Shared = ParitySamples.Read<Samples>("registrationSamples.json");

    [Fact]
    public void Email_rules_agree_with_the_shared_samples()
    {
        Assert.NotEmpty(Shared.Emails);
        Assert.All(Shared.Emails, sample =>
        {
            var errors = RegistrationValidator.Validate(sample.Value, Password, Configured);

            if (sample.Valid)
            {
                Assert.Empty(errors);
            }
            else
            {
                var error = Assert.Single(errors);
                Assert.Equal("email", error.Key);
                Assert.Equal([EmailMessage], error.Value);
            }
        });
    }

    [Fact]
    public void Password_rules_agree_with_the_shared_samples()
    {
        Assert.NotEmpty(Shared.Passwords);
        Assert.All(Shared.Passwords, sample =>
        {
            var errors = RegistrationValidator.Validate(Email, sample.Value, Configured);

            // Server messages end with a full stop.
            Assert.Equal(
                sample.Failures.Select(failure => failure + "."),
                errors.GetValueOrDefault("password") ?? []);
            Assert.False(errors.ContainsKey("email"));
        });
    }

    // Identity itself must accept exactly what these rules accept.
    [Fact]
    public async Task The_samples_agree_with_Identitys_password_validator()
    {
        var store = NSubstitute.Substitute.For<IUserStore<object>>();
        using var userManager = new UserManager<object>(
            store, Options.Create(Configured), null!, [], [], null!, null!, null!, null!);
        var validator = new PasswordValidator<object>();

        foreach (var sample in Shared.Passwords)
        {
            var result = await validator.ValidateAsync(userManager, new object(), sample.Value);
            Assert.True(
                result.Succeeded == (sample.Failures.Length == 0),
                $"Identity disagrees on \"{sample.Value}\"");
        }
    }

    [Fact]
    public void Email_and_password_are_limited_to_256_characters()
    {
        var longest = new string('a', 244) + "@example.com";
        var password = "Aa1!" + new string('a', 252);

        Assert.Empty(RegistrationValidator.Validate(longest, password, Configured));
        var errors = RegistrationValidator.Validate("a" + longest, password + "a", Configured);

        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Equal(["Use at most 256 characters."], errors["password"]);
    }

    [Fact]
    public void Missing_values_name_both_fields()
    {
        var errors = RegistrationValidator.Validate(null, null, Configured);

        Assert.Equal([EmailMessage], errors["email"]);
        Assert.Contains("Use at least 12 characters.", errors["password"]);
    }

    [Fact]
    public void Rules_are_read_from_the_Identity_options()
    {
        var options = new IdentityOptions();
        options.Password.RequiredLength = 4;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.AllowedUserNameCharacters = string.Empty;

        Assert.Empty(RegistrationValidator.Validate("o'brien@example.com", "aaaa", options));
        Assert.Equal(
            ["Use at least 4 characters."],
            RegistrationValidator.Validate(Email, "aaa", options)["password"]);
    }

    private static IdentityOptions ConfiguredOptions()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Clutch"] = "Server=not-used",
            })
            .Build());
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<IdentityOptions>>().Value;
    }

    private sealed record Samples(EmailSample[] Emails, PasswordSample[] Passwords);

    private sealed record EmailSample(string Value, bool Valid);

    private sealed record PasswordSample(string Value, string[] Failures);
}

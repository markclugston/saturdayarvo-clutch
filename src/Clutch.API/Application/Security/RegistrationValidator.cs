using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Clutch.API.Application.Security;

/// <summary>
/// The registration rules, checked before Identity so each failing one can be named. They are read
/// from <see cref="IdentityOptions"/>, and none depends on which accounts exist.
/// </summary>
public static class RegistrationValidator
{
    public const int MaximumLength = 256;

    /// <summary>The messages for each failing field; empty when both are valid.</summary>
    public static IReadOnlyDictionary<string, string[]> Validate(
        string? email,
        string? password,
        IdentityOptions options)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (!IsValidEmail(email, options.User.AllowedUserNameCharacters))
        {
            errors["email"] = [$"Enter a valid email address of up to {MaximumLength} characters."];
        }

        var failures = PasswordFailures(password ?? string.Empty, options.Password);
        if (failures.Count > 0)
        {
            errors["password"] = [.. failures];
        }

        return errors;
    }

    // The email is also the user name, so Identity's user name characters apply to it.
    private static bool IsValidEmail(string? email, string? allowedCharacters) =>
        !string.IsNullOrWhiteSpace(email)
        && email.Length <= MaximumLength
        && new EmailAddressAttribute().IsValid(email)
        && (string.IsNullOrEmpty(allowedCharacters)
            || email.All(character => allowedCharacters.Contains(character)));

    // The character classes are those of Identity's PasswordValidator.
    private static List<string> PasswordFailures(string password, PasswordOptions rules)
    {
        var failures = new List<string>();
        if (password.Length < rules.RequiredLength)
        {
            failures.Add($"Use at least {rules.RequiredLength} characters.");
        }

        if (password.Length > MaximumLength)
        {
            failures.Add($"Use at most {MaximumLength} characters.");
        }

        if (rules.RequireUppercase && !password.Any(char.IsAsciiLetterUpper))
        {
            failures.Add("Include an uppercase letter.");
        }

        if (rules.RequireLowercase && !password.Any(char.IsAsciiLetterLower))
        {
            failures.Add("Include a lowercase letter.");
        }

        if (rules.RequireDigit && !password.Any(char.IsAsciiDigit))
        {
            failures.Add("Include a number.");
        }

        if (rules.RequireNonAlphanumeric && password.All(char.IsAsciiLetterOrDigit))
        {
            failures.Add("Include a symbol.");
        }

        return failures;
    }
}

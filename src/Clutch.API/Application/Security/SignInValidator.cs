using Microsoft.AspNetCore.Identity;

namespace Clutch.API.Application.Security;

/// <summary>
/// What sign-in details must look like, checked before any account is looked for. Only what was
/// typed is judged, so a failure here says nothing about which accounts exist. The registration
/// password rules do not apply: they judge a new password, not one being tried.
/// </summary>
public static class SignInValidator
{
    /// <summary>The messages for each failing field; empty when both are well formed.</summary>
    public static IReadOnlyDictionary<string, string[]> Validate(
        string? email,
        string? password,
        IdentityOptions options)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (!RegistrationValidator.IsValidEmail(email, options.User.AllowedUserNameCharacters))
        {
            errors["email"] = [RegistrationValidator.EmailMessage];
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            errors["password"] = ["Enter your password."];
        }
        else if (password.Length > RegistrationValidator.MaximumLength)
        {
            errors["password"] = [RegistrationValidator.TooLongPasswordMessage];
        }

        return errors;
    }
}

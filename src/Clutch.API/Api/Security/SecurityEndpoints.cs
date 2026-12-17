using System.Security.Claims;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Budget;
using Clutch.API.Application.Security;
using Clutch.API.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Clutch.API.Api.Security;

public static class SecurityEndpoints
{
    public static IEndpointRouteBuilder MapSecurityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/security")
            .WithTags("Security")
            .WithRequestBodyLimit(RequestBodyLimit.SecurityRequestBytes);

        group.MapGet("/csrf-token", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new CsrfTokenResponse(
                tokens.RequestToken
                    ?? throw new InvalidOperationException("The anti-forgery request token was not issued.")));
        }).AllowAnonymous();

        group.MapPost("/register", async (
            HttpRequest request,
            UserManager<ApplicationUser> userManager,
            IOptions<IdentityOptions> identityOptions,
            CancellationToken cancellationToken) =>
        {
            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var email = body.Text("email");
            var password = body.Text("password");
            body.ThrowIfWrongTypes();

            var errors = new Dictionary<string, string[]>(
                RegistrationValidator.Validate(email, password, identityOptions.Value));
            // Looked for beside the other rules, so every failing field is named at once.
            if (!errors.ContainsKey("email") && await userManager.FindByEmailAsync(email!) is not null)
            {
                errors["email"] = [AccountExistsMessage];
            }

            if (errors.Count > 0)
            {
                throw InvalidRegistration(errors);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
            };
            IdentityResult result;
            try
            {
                result = await userManager.CreateAsync(user, password!);
            }
            // Another request registered the address after the check above.
            catch (DbUpdateException exception)
                when (exception.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw AccountExists();
            }

            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code
                    is nameof(IdentityErrorDescriber.DuplicateUserName)
                    or nameof(IdentityErrorDescriber.DuplicateEmail)))
                {
                    throw AccountExists();
                }

                return Results.Problem(
                    title: "The account could not be created.",
                    detail: "Check that your password meets the requirements, or try signing in if you already have an account.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return Results.Created("/api/security/session", new RegistrationResponse(user.Id));
        }).AllowAnonymous().RequireRateLimiting(SecurityRateLimits.RegistrationPolicy)
            .Accepts<RegisterRequest>("application/json");

        group.MapGet("/session", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user is null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var roles = await userManager.GetRolesAsync(user);
            return Results.Ok(new SessionResponse(userId, roles.ToArray()));
        }).RequireAuthorization();

        group.MapPost("/login", async (
            HttpRequest request,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IOptions<IdentityOptions> identityOptions,
            CancellationToken cancellationToken) =>
        {
            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var email = body.Text("email");
            var password = body.Text("password");
            body.ThrowIfWrongTypes();

            // Only what was typed is judged, before any account is looked for. Every failure past
            // this point is the same, whatever is wrong with the credentials.
            var errors = SignInValidator.Validate(email, password, identityOptions.Value);
            if (errors.Count > 0)
            {
                throw new ApiProblemException(
                    StatusCodes.Status400BadRequest,
                    "The sign-in details are invalid.",
                    "Correct the highlighted fields and try again.",
                    errors);
            }

            var user = await userManager.FindByEmailAsync(email!);
            if (user is null)
            {
                return Results.Problem(
                    title: "The sign-in details are invalid.",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var result = await signInManager.PasswordSignInAsync(
                user,
                password!,
                isPersistent: false,
                lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                return Results.Problem(
                    title: "The sign-in details are invalid.",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(SecurityRateLimits.SignInPolicy)
            .Accepts<LoginRequest>("application/json");

        group.MapPost("/logout", async (
            ClaimsPrincipal principal,
            SignInManager<ApplicationUser> signInManager,
            BudgetEventsHub budgetEvents) =>
        {
            await signInManager.SignOutAsync();
            // Open Budget page streams on this instance end with the sign-in; others end within
            // their maximum lifetime (BudgetEventStream).
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
            {
                budgetEvents.EndAll(userId);
            }

            return Results.NoContent();
        }).RequireAuthorization();

        return endpoints;
    }

    private const string AccountExistsMessage = "An account with this email already exists.";

    private static ApiProblemException AccountExists() =>
        InvalidRegistration(new Dictionary<string, string[]> { ["email"] = [AccountExistsMessage] });

    private static ApiProblemException InvalidRegistration(IReadOnlyDictionary<string, string[]> errors) =>
        new(
            StatusCodes.Status400BadRequest,
            "The registration details are invalid.",
            "Correct the highlighted fields and try again.",
            errors);

    private sealed record CsrfTokenResponse(string RequestToken);

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record RegisterRequest(string Email, string Password);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record RegistrationResponse(string Id);

    private sealed record SessionResponse(string Id, IReadOnlyList<string> Roles);
}

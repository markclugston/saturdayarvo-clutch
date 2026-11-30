using System.Security.Claims;
using Clutch.API.Api.Endpoints;
using Clutch.API.Api.ProblemDetails;
using Clutch.API.Application.Security;
using Clutch.API.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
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

            // Checked before the account is looked for, so a broken rule answers alike whether or
            // not the email is registered.
            var errors = RegistrationValidator.Validate(email, password, identityOptions.Value);
            if (errors.Count > 0)
            {
                throw new ApiProblemException(
                    StatusCodes.Status400BadRequest,
                    "The registration details are invalid.",
                    "Correct the highlighted fields and try again.",
                    errors);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
            };
            var result = await userManager.CreateAsync(user, password!);
            if (!result.Succeeded)
            {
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
            CancellationToken cancellationToken) =>
        {
            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var email = body.Text("email");
            var password = body.Text("password");

            // A wrong-typed value gets the same failure as any other: sign-in names no field.
            if (body.HasWrongTypes
                || string.IsNullOrWhiteSpace(email)
                || email.Length > RegistrationValidator.MaximumLength
                || string.IsNullOrWhiteSpace(password)
                || password.Length > RegistrationValidator.MaximumLength)
            {
                return Results.Problem(
                    title: "The sign-in details are invalid.",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                return Results.Problem(
                    title: "The sign-in details are invalid.",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var result = await signInManager.PasswordSignInAsync(
                user,
                password,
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

        group.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        return endpoints;
    }

    private sealed record CsrfTokenResponse(string RequestToken);

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record RegisterRequest(string Email, string Password);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record RegistrationResponse(string Id);

    private sealed record SessionResponse(string Id, IReadOnlyList<string> Roles);
}

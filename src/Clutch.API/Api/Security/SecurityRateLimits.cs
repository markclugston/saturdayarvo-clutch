using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Clutch.API.Application.Security;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Clutch.API.Api.Security;

// Per-address fixed windows for sign-in and registration, in front of the per-account lockout.
public sealed class SecurityRateLimitOptions
{
    public const string SectionName = "Security:RateLimits";

    public int SignInPermitLimit { get; set; } = 10;

    public TimeSpan SignInWindow { get; set; } = TimeSpan.FromMinutes(1);

    public int RegistrationPermitLimit { get; set; } = 5;

    public TimeSpan RegistrationWindow { get; set; } = TimeSpan.FromHours(1);
}

public static class SecurityRateLimits
{
    public const string SignInPolicy = "sign-in";
    public const string RegistrationPolicy = "registration";

    // Requests with no known address share one partition, so they cannot escape the limit.
    private const string UnknownAddress = "unknown";

    public static IServiceCollection AddSecurityRateLimits(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<SecurityRateLimitOptions>()
            .Bind(configuration.GetSection(SecurityRateLimitOptions.SectionName))
            .Validate(
                options => options.SignInPermitLimit > 0
                    && options.RegistrationPermitLimit > 0
                    && options.SignInWindow > TimeSpan.Zero
                    && options.RegistrationWindow > TimeSpan.Zero,
                "Security rate limits must be positive.")
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(SignInPolicy, context =>
            {
                var options = Options(context);
                return Partition(context, options.SignInPermitLimit, options.SignInWindow);
            });
            limiter.AddPolicy(RegistrationPolicy, context =>
            {
                var options = Options(context);
                return Partition(context, options.RegistrationPermitLimit, options.RegistrationWindow);
            });
            limiter.OnRejected = RejectAsync;
        });

        return services;
    }

    private static SecurityRateLimitOptions Options(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<SecurityRateLimitOptions>>().Value;

    private static RateLimitPartition<string> Partition(
        HttpContext context,
        int permitLimit,
        TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true,
            });

    // An IPv6 host usually holds a whole /64, so the prefix is the source; otherwise one host could
    // rotate through addresses to escape the limit.
    public static string PartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return UnknownAddress;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    private static async ValueTask RejectAsync(
        OnRejectedContext rejected,
        CancellationToken cancellationToken)
    {
        var context = rejected.HttpContext;
        var endpoint = context.GetEndpoint()?.Metadata
            .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown";

        SecurityMetrics.RecordRateLimitRejection(endpoint);
        context.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(SecurityRateLimits))
            .LogWarning("A {Endpoint} request was refused by the rate limit.", endpoint);

        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds)
                .ToString(CultureInfo.InvariantCulture);
        }

        await Results.Problem(
            title: "Too many attempts.",
            detail: "Too many attempts. Try again later.",
            statusCode: StatusCodes.Status429TooManyRequests).ExecuteAsync(context);
    }
}

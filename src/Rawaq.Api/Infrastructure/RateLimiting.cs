using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Rawaq.Api.Infrastructure;

/// <summary>Names of the rate-limit policies (spec 00 section 4.6). Attach with <c>.RequireRateLimiting(RateLimitPolicies.X)</c>.</summary>
public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string PublicWrite = "public-write";
    public const string PublicRead = "public-read";
    public const string AnalyticsIngest = "analytics-ingest";

    /// <summary>Spec 11 R6: questions to the assistant, per signed-in user (not per IP).</summary>
    public const string Assistant = "assistant";
}

/// <summary>
/// Per-IP limits, configurable under <c>RateLimiting:*</c>. The IP is the real client address (ForwardedHeaders runs first, and
/// only trusts the proxy network). A rejection is a 429 problem+json with <c>Retry-After</c>.
/// </summary>
public static class RateLimiting
{
    public static IServiceCollection AddRawaqRateLimiting(this IServiceCollection services, IConfiguration configuration) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, token) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? (int)Math.Ceiling(value.TotalSeconds) : 60;
                context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Detail = "تجاوزت الحد المسموح من الطلبات. انتظر قليلاً ثم أعد المحاولة.",
                        Extensions = { ["code"] = "RateLimit.Exceeded" },
                    },
                });
                _ = token;
            };

            options.AddPolicy(RateLimitPolicies.Login, http => RateLimitPartition.GetFixedWindowLimiter(Ip(http), _ =>
                new FixedWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:Login:PermitLimit", 10),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            options.AddPolicy(RateLimitPolicies.PublicWrite, http => RateLimitPartition.GetTokenBucketLimiter(Ip(http), _ =>
                new TokenBucketRateLimiterOptions
                {
                    TokenLimit = configuration.GetValue("RateLimiting:PublicWrite:Tokens", 10),
                    TokensPerPeriod = configuration.GetValue("RateLimiting:PublicWrite:PerMinute", 10),
                    ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(RateLimitPolicies.PublicRead, http => RateLimitPartition.GetSlidingWindowLimiter(Ip(http), _ =>
                new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:PublicRead:PermitLimit", 300),
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                }));

            options.AddPolicy(RateLimitPolicies.AnalyticsIngest, http => RateLimitPartition.GetFixedWindowLimiter(Ip(http), _ =>
                new FixedWindowRateLimiterOptions
                {
                    PermitLimit = configuration.GetValue("RateLimiting:AnalyticsIngest:PermitLimit", 60),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            // Per user: the stream endpoint is authenticated, so the partition is the token's subject (the IP only as a fallback).
            options.AddPolicy(RateLimitPolicies.Assistant, http => RateLimitPartition.GetTokenBucketLimiter("user:" + (http.User.FindFirst("sub")?.Value ?? Ip(http)), _ =>
                new TokenBucketRateLimiterOptions
                {
                    TokenLimit = configuration.GetValue("RateLimiting:Assistant:Tokens", 6),
                    TokensPerPeriod = configuration.GetValue("RateLimiting:Assistant:PerMinute", 6),
                    ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
        });

    private static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

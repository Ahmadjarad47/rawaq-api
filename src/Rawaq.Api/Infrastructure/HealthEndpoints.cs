using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// <c>GET /health</c>: Postgres, Redis and outbox lag as JSON (503 when unhealthy, 200 when degraded).
/// <c>GET /health/live</c>: always 200 while the process runs.
/// <c>GET /health/ready</c> (part 26): only the checks tagged <c>ready</c> (Postgres, Redis, outbox); 503 when unhealthy, 200 when degraded.
/// The <c>backup</c> check of <c>/health</c> is tagged <c>ops</c>, not <c>ready</c>, on purpose (R11). All anonymous and outside the rate limiter.
/// </summary>
public static class HealthEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapRawaqHealth(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = Write }).AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = Write }).AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready"), ResponseWriter = Write }).AllowAnonymous().DisableRateLimiting();
        return app;
    }

    private static Task Write(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                durationMs = (int)e.Value.Duration.TotalMilliseconds,
            }),
        }, Json));
    }
}

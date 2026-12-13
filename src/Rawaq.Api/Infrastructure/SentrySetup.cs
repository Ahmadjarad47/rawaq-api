using Sentry;
using Sentry.AspNetCore;
using Serilog;
using Serilog.Events;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Error tracking (spec 26 section 2.7): off unless <c>Sentry:Dsn</c> is set, so by default nothing leaves the server. Any Sentry-compatible
/// DSN works (sentry.io, self-hosted GlitchTip). Only <c>Error</c> and above is sent, no personal data (R12): <c>SendDefaultPii</c> is off and the
/// <c>Authorization</c> and <c>Cookie</c> headers, the cookies and the request body are removed before anything is sent. No tracing.
/// </summary>
public static class SentrySetup
{
    public static bool IsEnabled(IConfiguration configuration) => !string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]);

    public static IWebHostBuilder UseRawaqSentry(this IWebHostBuilder host, IConfiguration configuration)
    {
        if (!IsEnabled(configuration))
        {
            return host;
        }

        return host.UseSentry((SentryAspNetCoreOptions options) =>
        {
            options.Dsn = configuration["Sentry:Dsn"];
            options.Environment = configuration["Sentry:Environment"] is { Length: > 0 } environment ? environment : "production";
            options.SendDefaultPii = false;
            options.TracesSampleRate = 0;
            options.MinimumEventLevel = LogLevel.Error;
            options.SetBeforeSend((@event, _) => Scrub(@event));
        });
    }

    /// <summary>The Serilog sink: <c>Error</c> and above become events (the SDK itself is started by <see cref="UseRawaqSentry"/>).</summary>
    public static LoggerConfiguration WriteToSentryWhenEnabled(this LoggerConfiguration logger, IConfiguration configuration) =>
        IsEnabled(configuration)
            ? logger.WriteTo.Sentry(options =>
            {
                options.MinimumEventLevel = LogEventLevel.Error;
                options.MinimumBreadcrumbLevel = LogEventLevel.Information;
            })
            : logger;

    /// <summary>Removes what must never leave the server from an event.</summary>
    public static SentryEvent Scrub(SentryEvent @event)
    {
        var request = @event.Request;
        foreach (var name in request.Headers.Keys.Where(IsSensitiveHeader).ToList())
        {
            request.Headers.Remove(name);
        }

        request.Cookies = null;
        request.Data = null;
        return @event;
    }

    private static bool IsSensitiveHeader(string name) =>
        name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
        || name.Equals("X-Api-Key", StringComparison.OrdinalIgnoreCase);
}

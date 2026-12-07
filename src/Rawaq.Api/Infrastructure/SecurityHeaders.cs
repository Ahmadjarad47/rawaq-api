namespace Rawaq.Api.Infrastructure;

/// <summary>Adds the basic hardening headers to every API response (the API serves JSON and a docs page, never framed content).</summary>
public static class SecurityHeaders
{
    public static IApplicationBuilder UseRawaqSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "no-referrer";
                headers["X-Frame-Options"] = "DENY";
                return Task.CompletedTask;
            });

            await next(context);
        });
}

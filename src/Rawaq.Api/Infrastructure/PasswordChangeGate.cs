using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// R16: while <c>must_change_password</c> is on, every API route refuses with 403 <c>Auth.PasswordChangeRequired</c> except
/// the ones needed to change it: <c>/auth/me</c>, <c>/auth/change-password</c>, <c>/auth/logout</c>, <c>/auth/refresh</c> and
/// <c>/auth/sessions</c>. Reads the cached access, so turning the flag on or off applies on the next request.
/// </summary>
public static class PasswordChangeGate
{
    private static readonly PathString[] Allowed =
    [
        "/api/v1/auth/me",
        "/api/v1/auth/change-password",
        "/api/v1/auth/logout",
        "/api/v1/auth/refresh",
        "/api/v1/auth/sessions",
    ];

    public static IApplicationBuilder UsePasswordChangeGate(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true
                && context.Request.Path.StartsWithSegments("/api/v1")
                && !Allowed.Any(path => context.Request.Path.StartsWithSegments(path))
                && Guid.TryParse(context.User.FindFirst("sub")?.Value, out var userId)
                && await context.RequestServices.GetRequiredService<IAccessService>().GetAsync(userId, context.RequestAborted) is { MustChangePassword: true })
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Detail = AuthErrors.PasswordChangeRequired.Description,
                        Extensions = { ["code"] = AuthErrors.PasswordChangeRequired.Code },
                    },
                });
                return;
            }

            await next(context);
        });
}

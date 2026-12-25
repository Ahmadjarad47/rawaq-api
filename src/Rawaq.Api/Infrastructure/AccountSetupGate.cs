using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// R16 and R23: while an account has something to finish first, every API route refuses with 403 except the ones needed to finish it.
/// <c>Auth.PasswordChangeRequired</c> while <c>must_change_password</c> is on, then <c>Auth.MfaSetupRequired</c> while two-step sign-in is
/// mandatory for the account and not linked (only when <c>Mfa:Enforce</c> is on). Reads the cached access, so it applies on the next request.
/// </summary>
public static class AccountSetupGate
{
    private static readonly PathString[] Allowed =
    [
        "/api/v1/auth/me",
        "/api/v1/auth/change-password",
        "/api/v1/auth/mfa",
        "/api/v1/auth/logout",
        "/api/v1/auth/refresh",
        "/api/v1/auth/sessions",
    ];

    public static IApplicationBuilder UseAccountSetupGate(this IApplicationBuilder app)
    {
        var mfaEnforced = app.ApplicationServices.GetRequiredService<IMfaPolicy>().Enforced;
        return app.Use(async (context, next) =>
        {
            if (await RefusalAsync(context, mfaEnforced) is { } error)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Detail = error.Description,
                        Extensions = { ["code"] = error.Code },
                    },
                });
                return;
            }

            await next(context);
        });
    }

    private static async ValueTask<Error?> RefusalAsync(HttpContext context, bool mfaEnforced)
    {
        if (context.User.Identity?.IsAuthenticated != true
            || !context.Request.Path.StartsWithSegments("/api/v1")
            || Allowed.Any(path => context.Request.Path.StartsWithSegments(path))
            || !Guid.TryParse(context.User.FindFirst("sub")?.Value, out var userId)
            || await context.RequestServices.GetRequiredService<IAccessService>().GetAsync(userId, context.RequestAborted) is not { } access)
        {
            return null;
        }

        return access.MustChangePassword ? AuthErrors.PasswordChangeRequired
            : mfaEnforced && access.MfaMissing ? AuthErrors.MfaSetupRequired
            : null;
    }
}

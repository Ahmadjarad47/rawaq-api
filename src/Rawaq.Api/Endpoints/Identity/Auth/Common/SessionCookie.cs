using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Endpoints.Identity.Auth.Common;

/// <summary>
/// The refresh token cookie: <c>rawaq_rt</c>, HttpOnly, Secure over https, SameSite=Strict, sent only to <c>/api/v1/auth</c>, 7 days.
/// The body of login and refresh never contains it.
/// </summary>
public static class SessionCookie
{
    public const string Name = "rawaq_rt";
    public const string Path = "/api/v1/auth";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    /// <summary>On success: sets the cookie and returns <c>{accessToken, expiresIn, user}</c>; on failure: the problem.</summary>
    public static IResult ToSessionResult(this Result<SessionResult> result, HttpResponse response)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var session = result.Value;
        response.Cookies.Append(Name, session.RefreshToken, Options(response.HttpContext.Request, TimeSpan.FromDays(7)));
        return Results.Ok(new SignInResponse(session.AccessToken, session.ExpiresIn, session.User));
    }

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(response.HttpContext.Request, null));

    /// <summary>
    /// <c>Secure</c> follows the scheme the browser used (the proxy's <c>X-Forwarded-Proto</c>): a Secure cookie sent over plain http is dropped by the browser, which signed the user out
    /// on every page load while the site runs on http without a domain. Over https (the normal case) it is always Secure.
    /// </summary>
    private static CookieOptions Options(HttpRequest request, TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        MaxAge = maxAge,
        IsEssential = true,
    };
}

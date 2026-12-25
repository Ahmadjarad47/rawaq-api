using Mediator;
using Rawaq.Api.Endpoints.Identity.Auth.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.Login;

namespace Rawaq.Api.Endpoints.Identity.Auth.Login;

internal sealed class LoginEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/login", async (LoginRequest request, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new LoginCommand(request.Email, request.Password, request.Code, http.Request.Headers.UserAgent.ToString()), ct))
                    .ToSessionResult(http.Response))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("تسجيل الدخول بالبريد وكلمة السر")
            .WithDescription("يرجع accessToken (15 دقيقة) و user في الجسم، والـ refresh token في cookie اسمه rawaq_rt (HttpOnly, Secure, SameSite=Strict, Path=/api/v1/auth, 7 أيام). إذا الحساب مفعّل عليه التحقق بخطوتين: 401 Auth.MfaRequired، وبينعاد الطلب نفسه مع code (رمز التطبيق أو رمز احتياطي)؛ رمز خاطئ 401 Auth.MfaInvalid وبينحسب محاولة فاشلة.");
}

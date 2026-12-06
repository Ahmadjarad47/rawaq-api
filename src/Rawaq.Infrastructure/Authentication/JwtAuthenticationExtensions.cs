using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// Bearer validation (Jwt:Issuer, Jwt:Audience, Jwt:SigningKey) plus the two checks a valid signature is not enough for:
/// the session behind the token must be alive and the user must still be allowed in (active, not archived). Permission
/// policies (<c>.RequireAuthorization("orders.view")</c>) are built from the key and answered by the cached access.
/// </summary>
public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured (at least 32 characters).");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = configuration["Jwt:Issuer"] ?? "rawaq",
                    ValidAudience = configuration["Jwt:Audience"] ?? "rawaq",
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtClaims.Name,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                options.Events = new JwtBearerEvents { OnTokenValidated = RejectDeadSessionsAsync };
            });

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        return services;
    }

    private static async Task RejectDeadSessionsAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirst(JwtClaims.Subject)?.Value, out var userId)
            || !Guid.TryParse(principal.FindFirst(JwtClaims.SessionId)?.Value, out var sessionId))
        {
            context.Fail("The token carries no user or session.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var cancellation = context.HttpContext.RequestAborted;
        if (!await services.GetRequiredService<SessionValidator>().IsActiveAsync(sessionId, userId, cancellation))
        {
            context.Fail("The session was ended.");
            return;
        }

        var access = await services.GetRequiredService<IAccessService>().GetAsync(userId, cancellation);
        if (access is null || !access.CanSignIn)
        {
            context.Fail("The account is not active.");
        }
    }
}

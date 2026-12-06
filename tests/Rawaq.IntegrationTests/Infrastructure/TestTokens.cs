using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>Issues Bearer tokens the API accepts (same signing key); part 01 replaces this with real login.</summary>
public static class TestTokens
{
    public const string SigningKey = "integration-tests-signing-key-0123456789-abcdef";

    public static string Create(Guid userId, Guid? sessionId = null, string name = "Test User")
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = userId.ToString(),
            ["sid"] = (sessionId ?? Guid.NewGuid()).ToString(),
            ["name"] = name,
        };

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "rawaq",
            Audience = "rawaq",
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(30),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256),
        });
    }
}

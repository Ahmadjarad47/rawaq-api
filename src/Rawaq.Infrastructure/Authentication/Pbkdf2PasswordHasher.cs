using Microsoft.AspNetCore.Identity;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// <see cref="IPasswordHasher"/> over the framework hasher (PBKDF2-HMAC-SHA512, 100k iterations, random salt, versioned format)
/// from <c>Microsoft.Extensions.Identity.Core</c>; no Identity tables are used.
/// </summary>
public sealed class Pbkdf2PasswordHasher : Application.Abstractions.Authentication.IPasswordHasher
{
    private static readonly object NoUser = new();
    private static readonly PasswordHasher<object> Hasher = new();

    // Verified against when the account does not exist, so the time spent is the same.
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(NoUser, Guid.NewGuid().ToString("N")));

    public string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public bool Verify(string hash, string password) =>
        Hasher.VerifyHashedPassword(NoUser, hash, password) != PasswordVerificationResult.Failed;

    public void BurnTime(string password) => _ = Hasher.VerifyHashedPassword(NoUser, DummyHash.Value, password);
}

namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>Encrypts the TOTP secrets at rest, bound to their user (a value copied to another row does not open).</summary>
public interface IMfaSecretProtector
{
    byte[] Protect(Guid userId, byte[] secret);

    /// <summary>Null when it cannot be opened (another key, or changed data).</summary>
    byte[]? Unprotect(Guid userId, byte[] protectedSecret);
}

using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// AES-256-GCM (nonce, tag, ciphertext) with the user id as associated data. The key is derived (HKDF) from <c>Mfa:EncryptionKey</c>,
/// or from <c>Jwt:SigningKey</c> when that is not set. Changing the key in use makes the linked apps useless: set
/// <c>Mfa:EncryptionKey</c> to the old signing key before rotating <c>Jwt:SigningKey</c>.
/// </summary>
public sealed class MfaSecretProtector : IMfaSecretProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public MfaSecretProtector(IConfiguration configuration)
    {
        var source = configuration["Mfa:EncryptionKey"];
        if (string.IsNullOrWhiteSpace(source))
        {
            source = configuration["Jwt:SigningKey"];
        }

        if (string.IsNullOrWhiteSpace(source) || source.Length < 32)
        {
            throw new InvalidOperationException("Mfa:EncryptionKey (or Jwt:SigningKey) must be at least 32 characters.");
        }

        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(source), 32, info: "rawaq:mfa-secret:v1"u8.ToArray());
    }

    public byte[] Protect(Guid userId, byte[] secret)
    {
        var output = new byte[NonceSize + TagSize + secret.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, secret, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize), userId.ToByteArray());
        return output;
    }

    public byte[]? Unprotect(Guid userId, byte[] protectedSecret)
    {
        if (protectedSecret.Length <= NonceSize + TagSize)
        {
            return null;
        }

        var secret = new byte[protectedSecret.Length - NonceSize - TagSize];
        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(
                protectedSecret.AsSpan(0, NonceSize), protectedSecret.AsSpan(NonceSize + TagSize), protectedSecret.AsSpan(NonceSize, TagSize), secret, userId.ToByteArray());
            return secret;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}

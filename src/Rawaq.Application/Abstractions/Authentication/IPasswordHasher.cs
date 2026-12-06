namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>Password hashing (PBKDF2-HMAC-SHA512, 100k iterations) behind an interface so the domain stays free of frameworks.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string hash, string password);

    /// <summary>
    /// Spends the time of one verification without a user, so an unknown e-mail and a wrong password cost the same (R1/R4).
    /// </summary>
    void BurnTime(string password);
}

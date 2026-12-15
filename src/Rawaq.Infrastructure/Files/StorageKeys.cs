using System.Text.RegularExpressions;

namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The one check of a storage key, the same for every <see cref="Rawaq.Application.Abstractions.Files.IFileStore"/>: lower-case letters, digits, <c>/ . _ -</c>, starting with a letter or a
/// digit, and no <c>..</c>. Keys are made by the server (spec 28 section 2.2), so a key that fails is a bug, not a user error: it throws and nothing is read, written or deleted.
/// </summary>
public static partial class StorageKeys
{
    /// <summary>The key itself, or <see cref="ArgumentException"/> when it is not a safe key.</summary>
    public static string EnsureSafe(string key)
    {
        if (string.IsNullOrEmpty(key) || !SafeKey().IsMatch(key) || key.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Unsafe storage key '{key}'.", nameof(key));
        }

        return key;
    }

    /// <summary>A listing prefix: empty (everything) or the start of a safe key, checked like one.</summary>
    public static string EnsureSafePrefix(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return prefix.Length == 0 ? prefix : EnsureSafe(prefix);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9/._-]*$")]
    private static partial Regex SafeKey();
}

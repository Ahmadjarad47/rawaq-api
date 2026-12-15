using System.Globalization;

namespace Rawaq.Infrastructure.Files.Migration;

/// <summary>
/// What one run of <c>files migrate</c> found (spec 28 section 2.6). Every key handled is counted once as copied, skipped (already right in the target), missing or mismatched;
/// <see cref="Orphans"/> says how many of those keys no row names. <see cref="Problems"/> has one line per missing or mismatched key, starting with that word and the key.
/// </summary>
public sealed record FilesMigrationReport(int Copied, int Skipped, int Missing, int Mismatched, int Orphans, IReadOnlyList<string> Problems)
{
    /// <summary>
    /// Lines starting with <c>info</c> and the key, which are not problems: with <c>--rows-only</c>, the orphans of the source the target lacks (they are counted in <see cref="Orphans"/> only).
    /// </summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Nothing missing and nothing different: the target holds every file. The command exits with 0 only then.</summary>
    public bool Ok => Missing == 0 && Mismatched == 0;

    /// <summary>The counts on one line, then <c>OK</c> or <c>FAILED</c>.</summary>
    public string Summary => string.Create(
        CultureInfo.InvariantCulture,
        $"copied {Copied}, skipped {Skipped}, missing {Missing}, mismatched {Mismatched}, orphans {Orphans}: {(Ok ? "OK" : "FAILED")}");
}

namespace Rawaq.Infrastructure.Files.Migration;

/// <summary>
/// The arguments of <c>files migrate</c> (spec 28 section 2.6), after the two words of the command: <see cref="Usage"/>. The direction is the local folder to the bucket unless
/// <c>--from</c>/<c>--to</c> say otherwise, and <c>--reverse</c> swaps it (the way back). <c>--rows-only</c> is the last check long after the switch (step 6): it implies <c>--verify-only</c>,
/// and an orphan of the source the target lacks is a note, not a problem; it checks the folder against the bucket only, so it is refused with <c>--reverse</c> or <c>--from s3</c> (on the
/// way back every orphan of the bucket must reach the folder, a note would hide one). Any other argument is refused, so a mistyped <c>--verify-only</c> never becomes a run that writes.
/// </summary>
public sealed record FilesMigrationOptions(string From, string To, bool VerifyOnly, bool RowsOnly)
{
    public const string Local = "local";

    public const string S3 = "s3";

    public const string Usage = "files migrate [--from local --to s3] [--verify-only] [--rows-only] [--reverse]";

    /// <summary>The bucket is the source (the way back to the folder).</summary>
    public bool FromS3 => From == S3;

    /// <summary>The options, or null with the reason in <paramref name="error"/>.</summary>
    public static FilesMigrationOptions? Parse(IReadOnlyList<string> args, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);
        var from = Local;
        var to = S3;
        var verifyOnly = false;
        var rowsOnly = false;
        var reverse = false;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--from" or "--to":
                    if (i + 1 >= args.Count || args[i + 1] is not (Local or S3))
                    {
                        error = $"{args[i]} takes {Local} or {S3}";
                        return null;
                    }

                    if (args[i] == "--from")
                    {
                        from = args[++i];
                    }
                    else
                    {
                        to = args[++i];
                    }

                    break;
                case "--verify-only":
                    verifyOnly = true;
                    break;
                case "--rows-only":
                    rowsOnly = true;
                    verifyOnly = true;
                    break;
                case "--reverse":
                    reverse = true;
                    break;
                default:
                    error = $"unknown argument '{args[i]}'";
                    return null;
            }
        }

        if (from == to)
        {
            error = "--from and --to name the same store";
            return null;
        }

        if (rowsOnly && (reverse || from == S3))
        {
            error = "--rows-only checks the folder against the bucket after the switch: it does not go with --reverse or --from s3";
            return null;
        }

        error = null;
        return reverse ? new FilesMigrationOptions(to, from, verifyOnly, rowsOnly) : new FilesMigrationOptions(from, to, verifyOnly, rowsOnly);
    }
}

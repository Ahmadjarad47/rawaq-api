using Rawaq.Application.Abstractions.Data;
using Rawaq.Infrastructure.Files;
using Rawaq.Infrastructure.Files.Migration;

namespace Rawaq.Api.Cli;

/// <summary>
/// <c>dotnet Rawaq.Api.dll files migrate [--from local --to s3] [--verify-only] [--reverse]</c> (spec 28 section 2.6): the one-off move of the Part 15 files into the bucket, run with the API's own
/// image and settings. Both stores come from <c>Files:Local</c> and <c>Files:S3</c>, whatever <c>Files:Provider</c> says. The output gets one line per problem, then the summary; the exit code
/// is <see cref="ExitOk"/> when nothing is missing or different, <see cref="ExitFailed"/> otherwise (also for wrong arguments, a missing bucket setting or a run that could not finish).
/// </summary>
public static partial class FilesCommand
{
    public const int ExitOk = 0;

    public const int ExitFailed = 2;

    /// <summary>The arguments start with <c>files migrate</c>: Program runs this command instead of the web host.</summary>
    public static bool IsFor(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Count >= 2 && args[0] == "files" && args[1] == "migrate";
    }

    /// <summary>Runs the command with <paramref name="args"/> as the process got them (<c>files migrate …</c>), writing to <paramref name="output"/> (standard output by default).</summary>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> args, TextWriter? output = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(args);
        output ??= Console.Out;
        if (FilesMigrationOptions.Parse([.. args.Skip(2)], out var error) is not { } options)
        {
            await output.WriteLineAsync($"files migrate: {error}. Usage: {FilesMigrationOptions.Usage}");
            return ExitFailed;
        }

        var files = services.GetRequiredService<IConfiguration>().GetSection(FileStorageOptions.Section).Get<FileStorageOptions>() ?? new();
        if (string.IsNullOrWhiteSpace(files.S3.Bucket))
        {
            await output.WriteLineAsync("files migrate: Files:S3:Bucket is not set, so there is no bucket to move the files to or from.");
            return ExitFailed;
        }

        // The folder must be there already (the store would create it): a wrong Files:Local:Root must not become an empty source, nor a new folder the way back fills.
        if (!Directory.Exists(files.Local.Root))
        {
            await output.WriteLineAsync($"files migrate: the folder of Files:Local:Root ({Path.GetFullPath(files.Local.Root)}) does not exist.");
            return ExitFailed;
        }

        var title = $"files migrate {options.From} -> {options.To}{(options.VerifyOnly ? " (verify only)" : string.Empty)}";
        try
        {
            using var client = S3FileStore.CreateClient(files.S3);
            var local = new LocalFileStore(files.Local.Root);
            var bucket = new S3FileStore(client, files.S3.Bucket);
            await using var scope = services.CreateAsyncScope();
            var migrator = new FilesMigrator(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), scope.ServiceProvider.GetRequiredService<ILogger<FilesMigrator>>());
            var report = options.FromS3
                ? await migrator.RunAsync(bucket, local, options.VerifyOnly, CancellationToken.None)
                : await migrator.RunAsync(local, bucket, options.VerifyOnly, CancellationToken.None);
            foreach (var problem in report.Problems)
            {
                await output.WriteLineAsync(problem);
            }

            await output.WriteLineAsync($"{title}: {report.Summary}");
            return report.Ok ? ExitOk : ExitFailed;
        }
        catch (Exception ex)
        {
            LogFailed(services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(FilesCommand).FullName!), ex);
            await output.WriteLineAsync($"{title}: could not finish: {ex.Message.ReplaceLineEndings(" ")}");
            return ExitFailed;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "files migrate could not finish")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Rawaq.Api.Cli;
using Rawaq.Infrastructure.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Files;

/// <summary>
/// S28.23 (spec 28 section 2.6): <c>files migrate</c> from a local folder to a real MinIO. It copies the Part 15 files under the same keys and proves them, runs again without copying twice,
/// names a damaged or missing file with a non-zero exit code, and brings the files back with <c>--reverse</c>. Every run is wrapped by <see cref="MigrateAsync"/>, which checks that the run's
/// source is exactly as it was before (every file with the same bytes and time on disk, every object version in the bucket and no delete marker) and that <c>--verify-only</c> wrote nothing.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class FilesMigrationTests(ApiFactory factory, MinioFixture minio) : IClassFixture<MinioFixture>, IAsyncLifetime
{
    /// <summary>A file in the folder that no row names (a row lost, or a file written by hand): it must still reach the bucket.</summary>
    private const string OrphanKey = "order/2025/01/0123456789abcdef0123456789abcdef.jpg";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawaq-migrate-" + Guid.NewGuid().ToString("N"));

    public Task InitializeAsync() => FilesApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        await FilesApi.ResetAsync(factory);
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task S28_23_migrate_copies_verifies_is_rerunnable_reports_damage_and_reverses()
    {
        await using var onLocal = Host("local");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: onLocal);
        var orderId = await FilesApi.OrderAsync(owner);
        await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Jpeg(400, 300));
        await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Pdf(), "plan.pdf", "document");
        Assert.Equal(HttpStatusCode.Created, (await FilesApi.SignAsync(owner, "order", orderId, FilesApi.Pad())).StatusCode);
        await new LocalFileStore(_root).SaveAsync(OrphanKey, FilesApi.Jpeg(20, 20), "image/jpeg", CancellationToken.None);
        var folder = Folder();
        Assert.Equal(6, folder.Count); // the photo and its thumbnail, the PDF, the signature and its thumbnail, the orphan

        // 1. Everything reaches the bucket under the same keys with the same bytes; each main file's sha256 is the row's. Exit 0.
        var first = await MigrateAsync(onLocal, "--from", "local", "--to", "s3");
        Assert.Equal(0, first.Exit);
        Assert.Equal(["files migrate local -> s3: copied 6, skipped 0, missing 0, mismatched 0, orphans 1: OK"], first.Lines);
        Assert.Equal(folder.Select(f => (f.Key, f.Sha256)), await BucketAsync());
        foreach (var (key, sha256) in await RowsAsync())
        {
            Assert.Equal(sha256, await BucketShaAsync(key));
        }

        // 2. A second run copies nothing: every file is already there with the same size and sha256.
        var second = await MigrateAsync(onLocal);
        Assert.Equal(0, second.Exit);
        Assert.Equal(["files migrate local -> s3: copied 0, skipped 6, missing 0, mismatched 0, orphans 1: OK"], second.Lines);

        // 3. A file damaged in the bucket: --verify-only fails and names its key, and leaves the damage alone (it writes nothing).
        var pdfKey = await factory.ScalarAsync("SELECT storage_key FROM files.attachments WHERE content_type = 'application/pdf'");
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        await root.PutObjectAsync(new PutObjectRequest { BucketName = MinioFixture.Bucket, Key = pdfKey, ContentBody = "%PDF-damaged" });
        var damaged = await BucketShaAsync(pdfKey);
        var verify = await MigrateAsync(onLocal, "--verify-only");
        Assert.Equal(2, verify.Exit);
        Assert.Equal(2, verify.Lines.Count);
        Assert.StartsWith($"mismatched {pdfKey} ", verify.Lines[0], StringComparison.Ordinal);
        Assert.Equal("files migrate local -> s3 (verify only): copied 0, skipped 5, missing 0, mismatched 1, orphans 1: FAILED", verify.Lines[1]);
        Assert.Equal(damaged, await BucketShaAsync(pdfKey));

        // 4. A row whose file is not in the folder (nor in the bucket): the run fails and names its key. The same run puts the damaged PDF right again.
        var lost = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Pdf(), "lost.pdf", "document");
        var lostKey = await factory.ScalarAsync($"SELECT storage_key FROM files.attachments WHERE id = '{FilesApi.IdOf(lost)}'");
        var lostPath = PathOf(lostKey);
        var lostBytes = await File.ReadAllBytesAsync(lostPath);
        File.Delete(lostPath);
        var missing = await MigrateAsync(onLocal);
        Assert.Equal(2, missing.Exit);
        Assert.Equal(2, missing.Lines.Count);
        Assert.StartsWith($"missing {lostKey} ", missing.Lines[0], StringComparison.Ordinal);
        Assert.EndsWith("missing 1, mismatched 0, orphans 1: FAILED", missing.Lines[1], StringComparison.Ordinal);
        Assert.Equal(folder.Single(f => f.Key == pdfKey).Sha256, await BucketShaAsync(pdfKey));

        // The file comes back from the backup: the next run copies it and is clean.
        await File.WriteAllBytesAsync(lostPath, lostBytes);
        Assert.Equal(0, (await MigrateAsync(onLocal)).Exit);

        // After the switch an upload goes to the bucket only; the last --verify-only before the volume is removed (section 2.6 step 6) still passes, as the bucket holds that file.
        await using var onS3 = Host("s3");
        using var ownerOnS3 = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: onS3);
        var late = await FilesApi.UploadOkAsync(ownerOnS3, "order", orderId, FilesApi.Jpeg(300, 200));
        var lateKey = await factory.ScalarAsync($"SELECT storage_key FROM files.attachments WHERE id = '{FilesApi.IdOf(late)}'");
        Assert.False(File.Exists(PathOf(lateKey)));
        Assert.Equal(0, (await MigrateAsync(onLocal, "--verify-only")).Exit);

        // 5. --reverse brings the file that is only in the bucket (and its thumbnail) back to the folder, with the same bytes.
        var back = await MigrateAsync(onLocal, "--from", "local", "--to", "s3", "--reverse");
        Assert.Equal(0, back.Exit);
        Assert.Equal(["files migrate s3 -> local: copied 2, skipped 7, missing 0, mismatched 0, orphans 1: OK"], back.Lines);
        Assert.Equal(await BucketShaAsync(lateKey), Sha256Of(await File.ReadAllBytesAsync(PathOf(lateKey))));
        Assert.Equal(await BucketAsync(), Folder().Select(f => (f.Key, f.Sha256)));

        // 6. Nothing was taken from a source: MigrateAsync checked it around every run above.
    }

    [Fact]
    public async Task S28_23_rows_only_after_the_switch_notes_the_orphans_the_bucket_dropped_but_still_fails_on_a_row_file_it_lacks()
    {
        await using var onLocal = Host("local");
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: onLocal);
        var orderId = await FilesApi.OrderAsync(owner);
        var kept = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Pdf(), "kept.pdf", "document");
        var purged = await FilesApi.UploadOkAsync(owner, "order", orderId, FilesApi.Jpeg(200, 100));
        const string catalogueKey = "catalog/0123456789abcdef0123456789abcdef/fedcba9876543210fedcba9876543210/480.webp";
        await new LocalFileStore(_root).SaveAsync(catalogueKey, new byte[] { 1, 2, 3 }, "image/webp", CancellationToken.None);
        Assert.Equal(0, (await MigrateAsync(onLocal)).Exit);

        // Long after the switch: the clean-up (R17) purged an attachment (its row, then its file and thumbnail in the bucket) and the catalogue sweeper a media file uploaded before the
        // switch, while the read-only volume still holds all three. (Every key this test put in the bucket is gone by its end: the class shares one bucket, which the first scenario compares
        // whole with its folder.)
        var purgedKey = await factory.ScalarAsync($"SELECT storage_key FROM files.attachments WHERE id = '{FilesApi.IdOf(purged)}'");
        var purgedThumbnail = await factory.ScalarAsync($"SELECT thumbnail_key FROM files.attachments WHERE id = '{FilesApi.IdOf(purged)}'");
        await factory.ExecuteAsync($"DELETE FROM files.attachments WHERE id = '{FilesApi.IdOf(purged)}'");
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        var bucket = new S3FileStore(root, MinioFixture.Bucket);
        string[] dropped = [.. new[] { purgedKey, purgedThumbnail, catalogueKey }.Order(StringComparer.Ordinal)];
        foreach (var key in dropped)
        {
            await bucket.DeleteAsync(key, CancellationToken.None);
        }

        // A plain --verify-only cannot tell them from orphans never copied, so it still fails (the step 3 check).
        var plain = await MigrateAsync(onLocal, "--verify-only");
        Assert.Equal(2, plain.Exit);
        Assert.Equal(
            [
                .. dropped.Select(key => $"missing {key} (orphan): not in the target"),
                "files migrate local -> s3 (verify only): copied 0, skipped 1, missing 3, mismatched 0, orphans 3: FAILED",
            ],
            plain.Lines);

        // --rows-only checks every row as before and only notes those orphans: exit 0.
        var rowsOnly = await MigrateAsync(onLocal, "--verify-only", "--rows-only");
        Assert.Equal(0, rowsOnly.Exit);
        Assert.Equal(
            [
                .. dropped.Select(key => $"info {key} (orphan): not in the target: purged after the switch or never copied; the step 3 run verified every orphan"),
                "files migrate local -> s3 (verify only, rows only): copied 0, skipped 1, missing 0, mismatched 0, orphans 3: OK",
            ],
            rowsOnly.Lines);

        // A row whose file the bucket lacks still fails with --rows-only, which alone implies --verify-only (MigrateAsync checks that neither store was written).
        var keptKey = await factory.ScalarAsync($"SELECT storage_key FROM files.attachments WHERE id = '{FilesApi.IdOf(kept)}'");
        await bucket.DeleteAsync(keptKey, CancellationToken.None);
        var broken = await MigrateAsync(onLocal, "--rows-only");
        Assert.Equal(2, broken.Exit);
        Assert.Equal(5, broken.Lines.Count);
        Assert.All(broken.Lines.Take(3), line => Assert.StartsWith("info ", line, StringComparison.Ordinal));
        Assert.Equal($"missing {keptKey} (attachment {FilesApi.IdOf(kept)}): not in the target", broken.Lines[3]);
        Assert.Equal("files migrate local -> s3 (verify only, rows only): copied 0, skipped 0, missing 1, mismatched 0, orphans 3: FAILED", broken.Lines[4]);
    }

    [Fact]
    public async Task S28_23_a_mistyped_argument_or_a_missing_folder_stops_the_command_before_it_reads_or_writes()
    {
        await using var onLocal = Host("local");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var versions = await VersionsAsync();

        var typo = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrate", "--verify_only"], output);
        var sameStore = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrate", "--from", "s3", "--to", "s3"], output);
        var noFolder = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrate", "--verify-only"], output);

        Assert.Equal((2, 2, 2), (typo, sameStore, noFolder));
        Assert.Equal(
            [
                "files migrate: unknown argument '--verify_only'. Usage: files migrate [--from local --to s3] [--verify-only] [--rows-only] [--reverse]",
                "files migrate: --from and --to name the same store. Usage: files migrate [--from local --to s3] [--verify-only] [--rows-only] [--reverse]",
                $"files migrate: the folder of Files:Local:Root ({_root}) does not exist.",
            ],
            output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.False(Directory.Exists(_root));
        Assert.Equal(versions, await VersionsAsync());
    }

    [Fact]
    public async Task S28_23_rows_only_is_refused_on_the_way_back_and_a_files_command_other_than_migrate_never_starts_the_api()
    {
        Directory.CreateDirectory(_root);
        await using var onLocal = Host("local");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var versions = await VersionsAsync();

        var withReverse = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrate", "--rows-only", "--reverse"], output);
        var fromBucket = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrate", "--verify-only", "--rows-only", "--from", "s3", "--to", "local"], output);
        var typo = await FilesCommand.RunAsync(onLocal.Services, ["files", "migrat"], output);
        var bare = await FilesCommand.RunAsync(onLocal.Services, ["files"], output);

        Assert.Equal((2, 2, 2, 2), (withReverse, fromBucket, typo, bare));
        const string rowsOnly = "files migrate: --rows-only checks the folder against the bucket after the switch: it does not go with --reverse or --from s3. "
            + "Usage: files migrate [--from local --to s3] [--verify-only] [--rows-only] [--reverse]";
        const string onlyMigrate = "files: the only command is migrate. Usage: files migrate [--from local --to s3] [--verify-only] [--rows-only] [--reverse]";
        Assert.Equal([rowsOnly, rowsOnly, onlyMigrate, onlyMigrate], output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
        Assert.Equal(versions, await VersionsAsync());

        // Program runs the command (exit 2 above) instead of the web host for any first word "files"; anything else is the API.
        Assert.True(FilesCommand.IsFor(["files"]));
        Assert.True(FilesCommand.IsFor(["files", "migrat"]));
        Assert.True(FilesCommand.IsFor(["files", "migrate", "--verify-only"]));
        Assert.False(FilesCommand.IsFor([]));
        Assert.False(FilesCommand.IsFor(["--urls", "http://+:8080"]));
    }

    /// <summary>
    /// Runs <c>files migrate</c> with the flags as the API image would, and checks that its source is untouched: the folder's files (bytes and time) going to the bucket, the bucket's
    /// object versions coming back with <c>--reverse</c>; with <c>--verify-only</c> both stay untouched.
    /// </summary>
    private async Task<(int Exit, IReadOnlyList<string> Lines)> MigrateAsync(WebApplicationFactory<Program> host, params string[] flags)
    {
        var reverse = flags.Contains("--reverse");
        var verifyOnly = flags.Contains("--verify-only") || flags.Contains("--rows-only");
        var folderBefore = Folder();
        var versionsBefore = await VersionsAsync();
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        var exit = await FilesCommand.RunAsync(host.Services, ["files", "migrate", .. flags], output);

        if (!reverse || verifyOnly)
        {
            Assert.Equal(folderBefore, Folder());
        }

        if (reverse || verifyOnly)
        {
            Assert.Equal(versionsBefore, await VersionsAsync());
        }

        return (exit, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    /// <summary>An API host whose store is <paramref name="provider"/>, with this test's folder as <c>Files:Local</c> and the MinIO bucket (the <c>rawaq-api</c> user) as <c>Files:S3</c>.</summary>
    private WebApplicationFactory<Program> Host(string provider) => factory.CreateHost(configure: builder => builder
        .UseSetting("Files:Provider", provider)
        .UseSetting("Files:Local:Root", _root)
        .UseSetting("Files:S3:ServiceUrl", minio.Endpoint)
        .UseSetting("Files:S3:Bucket", MinioFixture.Bucket)
        .UseSetting("Files:S3:AccessKey", MinioFixture.ApiAccessKey)
        .UseSetting("Files:S3:SecretKey", MinioFixture.ApiSecretKey));

    /// <summary>Every file of the folder by key: its sha256 and when it was last written.</summary>
    private List<(string Key, string Sha256, DateTime Written)> Folder() =>
        [.. Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(path => (Key: Path.GetRelativePath(_root, path).Replace(Path.DirectorySeparatorChar, '/'), Sha256: Sha256Of(File.ReadAllBytes(path)), Written: File.GetLastWriteTimeUtc(path)))
            .OrderBy(f => f.Key, StringComparer.Ordinal)];

    /// <summary>Every object of the bucket by key with the sha256 of its bytes.</summary>
    private async Task<List<(string Key, string Sha256)>> BucketAsync()
    {
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        var objects = await new S3FileStore(root, MinioFixture.Bucket).ListAsync(string.Empty, CancellationToken.None);
        var list = new List<(string Key, string Sha256)>();
        foreach (var key in objects.Select(o => o.Key).Order(StringComparer.Ordinal))
        {
            list.Add((key, (await BucketShaAsync(key))!));
        }

        return list;
    }

    private async Task<string?> BucketShaAsync(string key)
    {
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        await using var content = await new S3FileStore(root, MinioFixture.Bucket).OpenReadAsync(key, CancellationToken.None);
        return content is null ? null : Convert.ToHexStringLower(await SHA256.HashDataAsync(content));
    }

    /// <summary>Every version and delete marker of the bucket: a write adds a version, a delete adds a marker.</summary>
    private async Task<List<string>> VersionsAsync()
    {
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        var versions = new List<string>();
        var request = new ListVersionsRequest { BucketName = MinioFixture.Bucket };
        ListVersionsResponse page;
        do
        {
            page = await root.ListVersionsAsync(request);
            versions.AddRange((page.Versions ?? []).Select(v => $"{v.Key} {v.VersionId} {(v.IsDeleteMarker == true ? "deleted" : "kept")}"));
            request.KeyMarker = page.NextKeyMarker;
            request.VersionIdMarker = page.NextVersionIdMarker;
        }
        while (page.IsTruncated == true);

        return [.. versions.Order(StringComparer.Ordinal)];
    }

    /// <summary>The storage key and the sha256 of every row.</summary>
    private async Task<List<(string Key, string Sha256)>> RowsAsync()
    {
        var rows = await factory.ScalarAsync("SELECT string_agg(storage_key || ' ' || sha256, ',') FROM files.attachments");
        return [.. rows.Split(',').Select(row => row.Split(' ')).Select(parts => (parts[0], parts[1]))];
    }

    private string PathOf(string key) => Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar));

    private static string Sha256Of(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}

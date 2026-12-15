using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Rawaq.Infrastructure.Files;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Files;

/// <summary>
/// S28.18 and S28.19 (spec 28 sections 2.3 and 2.4): the S3 store on a real MinIO set up by <c>ops/minio/init.sh</c>, used with the <c>rawaq-api</c> user's keys as the API uses it; then what that
/// user, the <c>rawaq-backup</c> user and an anonymous caller may not do. The last test is the local store's listing (no container).
/// </summary>
[Collection(MinioCollection.Name)]
public sealed class S3FileStoreTests(MinioFixture minio) : IDisposable
{
    private readonly string _localRoot = Path.Combine(Path.GetTempPath(), "rawaq-store-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_localRoot))
        {
            Directory.Delete(_localRoot, recursive: true);
        }
    }

    [Fact]
    public async Task S28_18_save_open_delete_roundtrip()
    {
        using var client = ApiClient();
        var store = new S3FileStore(client, MinioFixture.Bucket);
        var key = UniqueKey("roundtrip", ".webp");

        await store.SaveAsync(key, new byte[] { 1, 2, 3 }, "image/webp", CancellationToken.None);
        await using (var read = await store.OpenReadAsync(key, CancellationToken.None))
        {
            Assert.NotNull(read);
            Assert.Equal([1, 2, 3], await ReadAllAsync(read));
        }

        await store.DeleteAsync(key, CancellationToken.None);
        await store.DeleteAsync(key, CancellationToken.None);
        Assert.Null(await store.OpenReadAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task S28_18_open_missing_returns_null()
    {
        using var client = ApiClient();
        var store = new S3FileStore(client, MinioFixture.Bucket);

        Assert.Null(await store.OpenReadAsync(UniqueKey("missing", ".jpg"), CancellationToken.None));
    }

    [Fact]
    public async Task S28_18_list_pages_past_1000_keys()
    {
        using var client = ApiClient();
        var store = new S3FileStore(client, MinioFixture.Bucket);
        const string prefix = "t/list/";
        await Parallel.ForEachAsync(Enumerable.Range(0, 1005), new ParallelOptions { MaxDegreeOfParallelism = 16 }, async (i, ct) =>
            await store.SaveAsync($"{prefix}{i:D4}.bin", new byte[] { 7 }, "application/octet-stream", ct));
        await store.SaveAsync("t/listed-not/0000.bin", new byte[] { 7 }, "application/octet-stream", CancellationToken.None);

        var listed = await store.ListAsync(prefix, CancellationToken.None);

        Assert.Equal(1005, listed.Count);
        Assert.Equal(1005, listed.Select(o => o.Key).Distinct().Count());
        Assert.All(listed, o =>
        {
            Assert.StartsWith(prefix, o.Key, StringComparison.Ordinal);
            Assert.Equal(1, o.Size);
            Assert.InRange(o.LastModified, DateTimeOffset.UtcNow.AddMinutes(-10), DateTimeOffset.UtcNow.AddMinutes(10));
        });
        Assert.Empty(await store.ListAsync("t/nothing-here/", CancellationToken.None));
    }

    [Theory]
    [InlineData("../outside.jpg")]
    [InlineData("t/../../outside.jpg")]
    [InlineData("/etc/passwd")]
    [InlineData("T/Upper.jpg")]
    [InlineData("")]
    public async Task S28_18_an_unsafe_key_is_refused_on_s3_like_on_the_local_store(string key)
    {
        using var client = ApiClient();
        var store = new S3FileStore(client, MinioFixture.Bucket);

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(key, new byte[] { 1 }, "image/jpeg", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => store.OpenReadAsync(key, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => store.DeleteAsync(key, CancellationToken.None));
        if (key.Length > 0)
        {
            // An empty prefix is a listing of everything (files migrate); any other prefix is checked like a key.
            await Assert.ThrowsAsync<ArgumentException>(() => store.ListAsync(key, CancellationToken.None));
        }

        await Assert.ThrowsAsync<ArgumentException>(() => new LocalFileStore(_localRoot).SaveAsync(key, new byte[] { 1 }, "image/jpeg", CancellationToken.None));
    }

    [Fact]
    public async Task S28_18_a_truncated_listing_without_a_continuation_token_stops_instead_of_looping()
    {
        var client = System.Reflection.DispatchProxy.Create<IAmazonS3, TruncatedListingS3>();
        var store = new S3FileStore(client, MinioFixture.Bucket);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.ListAsync("t/", CancellationToken.None));

        Assert.Contains("no continuation token", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, ((TruncatedListingS3)client).ListCalls);
    }

    [Fact]
    public async Task S28_18_open_is_streamed_not_buffered()
    {
        using var client = ApiClient();
        var store = new S3FileStore(client, MinioFixture.Bucket);
        var key = UniqueKey("big", ".glb");
        var content = new byte[1_048_576];
        Random.Shared.NextBytes(content);
        await store.SaveAsync(key, content, "model/gltf-binary", CancellationToken.None);

        var stream = await store.OpenReadAsync(key, CancellationToken.None);

        Assert.NotNull(stream);
        Assert.False(stream is MemoryStream);
        Assert.Equal(1_048_576, stream.Length);
        Assert.Equal(content, await ReadAllAsync(stream));
        await stream.DisposeAsync();
        Assert.False(stream.CanRead);
    }

    [Fact]
    public async Task S28_19_api_user_cannot_create_bucket_or_write_elsewhere()
    {
        using var api = ApiClient();
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        var other = "rawaq-other-" + Guid.NewGuid().ToString("N")[..8];
        await root.PutBucketAsync(other);

        await AssertAccessDeniedAsync(() => api.PutBucketAsync("rawaq-made-by-api-" + Guid.NewGuid().ToString("N")[..8]));
        await AssertAccessDeniedAsync(() => api.PutObjectAsync(new PutObjectRequest { BucketName = other, Key = "x.bin", ContentBody = "x" }));
    }

    [Fact]
    public async Task S28_19_api_user_cannot_delete_object_versions()
    {
        using var api = ApiClient();
        var key = UniqueKey("versioned", ".jpg");
        var put = await api.PutObjectAsync(new PutObjectRequest { BucketName = MinioFixture.Bucket, Key = key, ContentBody = "v1" });
        Assert.False(string.IsNullOrEmpty(put.VersionId));

        await AssertAccessDeniedAsync(() => api.DeleteObjectAsync(new DeleteObjectRequest { BucketName = MinioFixture.Bucket, Key = key, VersionId = put.VersionId }));
    }

    [Fact]
    public async Task S28_19_backup_user_is_read_only()
    {
        using var api = ApiClient();
        using var backup = minio.Client(MinioFixture.BackupAccessKey, MinioFixture.BackupSecretKey);
        var key = UniqueKey("backup", ".jpg");
        await new S3FileStore(api, MinioFixture.Bucket).SaveAsync(key, new byte[] { 4, 5, 6 }, "image/jpeg", CancellationToken.None);

        await using (var read = await new S3FileStore(backup, MinioFixture.Bucket).OpenReadAsync(key, CancellationToken.None))
        {
            Assert.NotNull(read);
            Assert.Equal([4, 5, 6], await ReadAllAsync(read));
        }

        Assert.Contains(await new S3FileStore(backup, MinioFixture.Bucket).ListAsync(key, CancellationToken.None), o => o.Key == key);
        await AssertAccessDeniedAsync(() => backup.PutObjectAsync(new PutObjectRequest { BucketName = MinioFixture.Bucket, Key = UniqueKey("by-backup", ".jpg"), ContentBody = "x" }));
        await AssertAccessDeniedAsync(() => backup.DeleteObjectAsync(MinioFixture.Bucket, key));
    }

    [Fact]
    public async Task S28_19_bucket_is_not_anonymous()
    {
        using var api = ApiClient();
        var key = UniqueKey("private", ".jpg");
        await new S3FileStore(api, MinioFixture.Bucket).SaveAsync(key, new byte[] { 1 }, "image/jpeg", CancellationToken.None);
        using var http = new HttpClient();

        using var response = await http.GetAsync(new Uri($"{minio.Endpoint}/{MinioFixture.Bucket}/{key}"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task S28_19_bucket_is_versioned_and_drops_noncurrent_versions_after_30_days()
    {
        using var root = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);

        var versioning = await root.GetBucketVersioningAsync(new GetBucketVersioningRequest { BucketName = MinioFixture.Bucket });
        var lifecycle = await root.GetLifecycleConfigurationAsync(MinioFixture.Bucket);

        Assert.Equal(VersionStatus.Enabled, versioning.VersioningConfig.Status);
        var rule = Assert.Single(lifecycle.Configuration.Rules);
        Assert.Equal(LifecycleRuleStatus.Enabled, rule.Status);
        Assert.Equal(30, rule.NoncurrentVersionExpiration.NoncurrentDays);
        Assert.True(rule.Expiration.ExpiredObjectDeleteMarker);
    }

    [Fact]
    public async Task Local_list_returns_keys_under_prefix()
    {
        var store = new LocalFileStore(_localRoot);
        await store.SaveAsync("catalog/a/1.webp", new byte[] { 1, 2 }, "image/webp", CancellationToken.None);
        await store.SaveAsync("catalog/a/b/2.jpg", new byte[] { 3 }, "image/jpeg", CancellationToken.None);
        await store.SaveAsync("order/2026/3.jpg", new byte[] { 4 }, "image/jpeg", CancellationToken.None);

        var listed = await store.ListAsync("catalog/", CancellationToken.None);

        Assert.Equal(["catalog/a/1.webp", "catalog/a/b/2.jpg"], listed.Select(o => o.Key).Order(StringComparer.Ordinal));
        Assert.Equal(2, listed.Single(o => o.Key == "catalog/a/1.webp").Size);
        Assert.All(listed, o => Assert.InRange(o.LastModified, DateTimeOffset.UtcNow.AddMinutes(-10), DateTimeOffset.UtcNow.AddMinutes(10)));
        Assert.Empty(await store.ListAsync("missing/", CancellationToken.None));
    }

    private AmazonS3Client ApiClient() => minio.Client(MinioFixture.ApiAccessKey, MinioFixture.ApiSecretKey);

    private static string UniqueKey(string name, string extension) => $"t/{name}/{Guid.NewGuid():N}{extension}";

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    private static async Task AssertAccessDeniedAsync(Func<Task> call)
    {
        var error = await Assert.ThrowsAsync<AmazonS3Exception>(call);
        Assert.Equal("AccessDenied", error.ErrorCode);
    }
}

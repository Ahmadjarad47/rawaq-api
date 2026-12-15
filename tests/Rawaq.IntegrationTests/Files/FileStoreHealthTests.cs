using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amazon.S3;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rawaq.Infrastructure.Files;
using Rawaq.Infrastructure.Health;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Files;

/// <summary>
/// Spec 28: the file store is on the readiness check (<c>files</c>, tag <c>ready</c>). On S3 one listing of at most one key in the configured bucket; on the local store a write and its
/// removal in the folder. A store the API cannot use makes <c>/health/ready</c> 503.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class FileStoreHealthTests(ApiFactory factory, MinioFixture minio) : IClassFixture<MinioFixture>, IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawaq-health-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Ready_is_200_on_the_bucket_and_503_on_a_bucket_the_api_user_cannot_list()
    {
        await using var good = Host(MinioFixture.Bucket);
        await using var wrong = Host("rawaq-missing-bucket");
        using var goodClient = good.CreateClient();
        using var wrongClient = wrong.CreateClient();

        var up = await goodClient.GetAsync("/health/ready");
        var down = await wrongClient.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, up.StatusCode);
        Assert.Equal("Healthy", FilesCheck(await up.Content.ReadFromJsonAsync<JsonElement>()));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Equal("Unhealthy", FilesCheck(await down.Content.ReadFromJsonAsync<JsonElement>()));
    }

    [Fact]
    public async Task The_s3_probe_lists_at_most_one_key_and_reports_the_store_error()
    {
        using var client = minio.Client(MinioFixture.ApiAccessKey, MinioFixture.ApiSecretKey);

        var good = await new FileStoreHealthCheck(new S3FileStore(client, MinioFixture.Bucket)).CheckHealthAsync(new HealthCheckContext());
        var wrong = await new FileStoreHealthCheck(new S3FileStore(client, "rawaq-missing-bucket")).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, good.Status);
        Assert.Equal(HealthStatus.Unhealthy, wrong.Status);
        Assert.IsType<AmazonS3Exception>(wrong.Exception);
    }

    [Fact]
    public async Task The_local_probe_leaves_nothing_behind_and_fails_once_the_folder_is_gone()
    {
        var store = new LocalFileStore(_root);
        var check = new FileStoreHealthCheck(store);

        var up = await check.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Healthy, up.Status);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));

        Directory.Delete(_root, recursive: true);
        var down = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, down.Status);
        Assert.IsType<DirectoryNotFoundException>(down.Exception);
    }

    private static string FilesCheck(JsonElement body) =>
        body.GetProperty("checks").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "files").GetProperty("status").GetString()!;

    /// <summary>An API host on the MinIO bucket <paramref name="bucket"/> with the <c>rawaq-api</c> user's keys.</summary>
    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Host(string bucket) => factory.CreateHost(configure: builder => builder
        .UseSetting("Files:Provider", "s3")
        .UseSetting("Files:S3:ServiceUrl", minio.Endpoint)
        .UseSetting("Files:S3:Bucket", bucket)
        .UseSetting("Files:S3:AccessKey", MinioFixture.ApiAccessKey)
        .UseSetting("Files:S3:SecretKey", MinioFixture.ApiSecretKey));
}

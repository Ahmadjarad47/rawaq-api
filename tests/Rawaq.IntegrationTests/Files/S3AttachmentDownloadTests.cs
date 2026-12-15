using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Files;

/// <summary>
/// S28.18 through the Part 15 download path: with <c>Files:Provider = s3</c> on a real MinIO, the content and the thumbnail of an attachment still go out with a <c>Content-Length</c>,
/// although the S3 stream is read as it arrives and cannot seek.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class S3AttachmentDownloadTests(ApiFactory factory, MinioFixture minio) : IClassFixture<MinioFixture>, IAsyncLifetime
{
    public Task InitializeAsync() => FilesApi.ResetAsync(factory);

    public Task DisposeAsync() => FilesApi.ResetAsync(factory);

    [Fact]
    public async Task S28_18_an_attachment_served_from_s3_keeps_its_content_length()
    {
        await using var host = factory.CreateHost(configure: builder => builder
            .UseSetting("Files:Provider", "s3")
            .UseSetting("Files:S3:ServiceUrl", minio.Endpoint)
            .UseSetting("Files:S3:Bucket", MinioFixture.Bucket)
            .UseSetting("Files:S3:AccessKey", MinioFixture.ApiAccessKey)
            .UseSetting("Files:S3:SecretKey", MinioFixture.ApiSecretKey));
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        var uploaded = await FilesApi.UploadOkAsync(owner, "order", await FilesApi.OrderAsync(owner), FilesApi.Jpeg(400, 300));
        var id = FilesApi.IdOf(uploaded);
        using var bucket = minio.Client(MinioFixture.RootAccessKey, MinioFixture.RootSecretKey);
        Assert.NotEmpty(await new Rawaq.Infrastructure.Files.S3FileStore(bucket, MinioFixture.Bucket).ListAsync("order/", CancellationToken.None));

        foreach (var path in new[] { $"{FilesApi.Files}/{id}/content", $"{FilesApi.Files}/{id}/thumbnail" })
        {
            using var response = await owner.GetAsync(path);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsByteArrayAsync();

            Assert.True(body.Length > 0, path);
            Assert.True(response.Content.Headers.NonValidated.TryGetValues("Content-Length", out var sent), path + " sent no Content-Length");
            Assert.Equal(body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), Assert.Single(sent));
        }
    }
}

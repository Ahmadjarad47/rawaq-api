using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Rawaq.Application.Abstractions.Files;

namespace Rawaq.Infrastructure.Files;

/// <summary>The S3-compatible <see cref="IFileStore"/> (<c>Files:Provider = s3</c>). Objects are private; the API reads them and serves them, there are no pre-signed links.</summary>
public sealed class S3FileStore(IAmazonS3 client, string bucket) : IFileStore
{
    public async Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        await client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = stream, ContentType = contentType, AutoCloseStream = false }, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetObjectAsync(bucket, key, cancellationToken);
            var copy = new MemoryStream();
            await response.ResponseStream.CopyToAsync(copy, cancellationToken);
            copy.Position = 0;
            return copy;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        await client.DeleteObjectAsync(bucket, key, cancellationToken);
}

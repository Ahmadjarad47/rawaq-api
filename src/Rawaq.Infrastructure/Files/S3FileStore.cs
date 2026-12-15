using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Rawaq.Application.Abstractions.Files;

namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The S3-compatible <see cref="IFileStore"/> (<c>Files:Provider = s3</c>). Objects are private; the API reads them and serves them, there are no pre-signed links. A read hands back the
/// response stream itself (<see cref="S3ResponseStream"/>), never a copy in memory (spec 28 section 2.3).
/// </summary>
public sealed class S3FileStore(IAmazonS3 client, string bucket) : IFileStore
{
    /// <summary>
    /// The client of the service the settings describe: path style or not, the endpoint of a non-AWS service, else the AWS region. The API (<c>AddFiles</c>) and <c>files migrate</c> both make
    /// theirs here, so the migration talks to the bucket exactly as the API will.
    /// </summary>
    public static AmazonS3Client CreateClient(S3StoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var config = new AmazonS3Config { ForcePathStyle = options.ForcePathStyle, AuthenticationRegion = options.Region };
        if (!string.IsNullOrWhiteSpace(options.ServiceUrl))
        {
            config.ServiceURL = options.ServiceUrl;
        }
        else
        {
            config.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(options.Region);
        }

        return new AmazonS3Client(new Amazon.Runtime.BasicAWSCredentials(options.AccessKey, options.SecretKey), config);
    }

    public async Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        await client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = stream, ContentType = contentType, AutoCloseStream = false }, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        GetObjectResponse response;
        try
        {
            response = await client.GetObjectAsync(bucket, key, cancellationToken);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        return new S3ResponseStream(response);
    }

    /// <summary><c>ListObjectsV2</c> page after page (at most 1,000 keys each) until the listing is no longer truncated.</summary>
    public async Task<IReadOnlyList<StoredObject>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        var objects = new List<StoredObject>();
        var request = new ListObjectsV2Request { BucketName = bucket, Prefix = prefix };
        ListObjectsV2Response page;
        do
        {
            page = await client.ListObjectsV2Async(request, cancellationToken);
            foreach (var item in page.S3Objects ?? [])
            {
                // S3 always sends LastModified; were it missing, "now" keeps the object from looking old enough for the sweep (R16).
                var modified = item.LastModified is { } at ? new DateTimeOffset(at.ToUniversalTime()) : DateTimeOffset.UtcNow;
                objects.Add(new StoredObject(item.Key, item.Size ?? 0, modified));
            }

            request.ContinuationToken = page.NextContinuationToken;
        }
        while (page.IsTruncated == true);

        return objects;
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        await client.DeleteObjectAsync(bucket, key, cancellationToken);
}

namespace Rawaq.Infrastructure.Files;

/// <summary>An S3-compatible bucket (AWS, MinIO, Cloudflare R2, Wasabi…). The bucket must stay private: the API serves every file.</summary>
public sealed class S3StoreOptions
{
    /// <summary>The endpoint of a non-AWS service (for example <c>https://minio.example.com</c>); empty for AWS itself.</summary>
    public string ServiceUrl { get; set; } = string.Empty;

    public string Bucket { get; set; } = string.Empty;

    public string Region { get; set; } = "us-east-1";

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Path-style addressing (<c>host/bucket/key</c>), which most S3-compatible services need.</summary>
    public bool ForcePathStyle { get; set; } = true;
}

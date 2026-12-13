namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The file store of the attachments (spec 15 section 2.3), section <c>Files</c>. <c>Provider</c> is <c>local</c> (the default: a folder, a docker volume in compose) or <c>s3</c>
/// (any S3-compatible service; off by default). Keys never come from a client.
/// </summary>
public sealed class FileStorageOptions
{
    public const string Section = "Files";

    public string Provider { get; set; } = "local";

    public LocalStoreOptions Local { get; set; } = new();

    public S3StoreOptions S3 { get; set; } = new();
}

namespace Rawaq.Infrastructure.Files;

/// <summary>The local disk store: the root folder (a relative path is under the working folder of the API: <c>/app/data/files</c> in the container).</summary>
public sealed class LocalStoreOptions
{
    public string Root { get; set; } = "data/files";
}

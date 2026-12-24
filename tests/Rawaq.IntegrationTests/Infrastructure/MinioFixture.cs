using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>
/// A real MinIO (spec 28 section 2.4) once per test run: the server on its own docker network, then <c>ops/minio/init.sh</c> in a second container on that network, exactly as compose
/// runs it (private bucket <c>rawaq-files</c>, versioning, the 30-day lifecycle, the least-privilege users <c>rawaq-api</c> and <c>rawaq-backup</c>). The script runs twice: the second run
/// proves it can run again on a server that is already set up.
/// </summary>
public sealed class MinioFixture : IAsyncLifetime
{
    public const string Bucket = "rawaq-files";

    public const string RootAccessKey = "rawaq-root";

    public const string RootSecretKey = "rawaq-root-secret-0123456789";

    public const string ApiAccessKey = "rawaq-api";

    public const string ApiSecretKey = "rawaq-api-secret-0123456789";

    public const string BackupAccessKey = "rawaq-backup";

    public const string BackupSecretKey = "rawaq-backup-secret-0123456789";

    private const string NetworkAlias = "minio";

    private const ushort Port = 9000;

    private readonly INetwork _network = new NetworkBuilder().Build();

    private readonly IContainer _server;

    public MinioFixture() =>
        _server = new ContainerBuilder(MinioImages.Server)
            .WithNetwork(_network)
            .WithNetworkAliases(NetworkAlias)
            .WithEnvironment("MINIO_ROOT_USER", RootAccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", RootSecretKey)
            .WithCommand("server", "/data", "--address", ":9000")
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(Port).ForPath("/minio/health/live")))
            .Build();

    /// <summary>The S3 endpoint as the host sees it (<c>Files:S3:ServiceUrl</c>).</summary>
    public string Endpoint => $"http://{_server.Hostname}:{_server.GetMappedPublicPort(Port)}";

    public async Task InitializeAsync()
    {
        await _network.CreateAsync();
        await _server.StartAsync();
        await RunInitAsync();
        await RunInitAsync();
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        await _network.DisposeAsync();
    }

    /// <summary>An S3 client with the given keys, configured like <c>AddFiles</c> configures the API's (path style, the service URL, region us-east-1).</summary>
    public AmazonS3Client Client(string accessKey, string secretKey) =>
        new(new BasicAWSCredentials(accessKey, secretKey), new AmazonS3Config { ServiceURL = Endpoint, ForcePathStyle = true, AuthenticationRegion = "us-east-1" });

    private async Task RunInitAsync()
    {
        await using var init = new ContainerBuilder(MinioImages.Server)
            .WithNetwork(_network)
            .WithEntrypoint("/bin/sh")
            .WithCommand("/ops/init.sh")
            .WithEnvironment("MINIO_URL", $"http://{NetworkAlias}:{Port}")
            .WithEnvironment("MINIO_ROOT_USER", RootAccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", RootSecretKey)
            .WithEnvironment("MINIO_API_KEY", ApiAccessKey)
            .WithEnvironment("MINIO_API_SECRET", ApiSecretKey)
            .WithEnvironment("MINIO_BACKUP_KEY", BackupAccessKey)
            .WithEnvironment("MINIO_BACKUP_SECRET", BackupSecretKey)
            .WithResourceMapping(DirectoryPath.Of(Path.Combine(RepositoryRoot(), "ops", "minio")), DirectoryPath.Of("/ops/"))
            .Build();
        await init.StartAsync();
        var exitCode = await init.GetExitCodeAsync();
        if (exitCode != 0)
        {
            var (stdout, stderr) = await init.GetLogsAsync();
            throw new InvalidOperationException($"ops/minio/init.sh exited with {exitCode}.\n{stdout}\n{stderr}");
        }
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Rawaq.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Rawaq.slnx not found above the test output folder.");
    }
}

[CollectionDefinition(Name)]
public sealed class MinioCollection : ICollectionFixture<MinioFixture>
{
    public const string Name = "minio";
}

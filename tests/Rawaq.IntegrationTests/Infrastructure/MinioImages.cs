namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>
/// The MinIO image of spec 28 section 2.4, pinned by digest (the free MinIO project no longer publishes images; Chainguard builds it from source with the fixes). Resolved with
/// <c>docker pull cgr.dev/chainguard/minio:latest</c> then <c>docker inspect --format '{{index .RepoDigests 0}}'</c> on 2026-12-15.
/// The image carries <c>mc</c> and <c>sh</c> as well, so it also runs <c>ops/minio/init.sh</c>: <c>cgr.dev/chainguard/minio-client</c> has <c>mc</c> as its entrypoint and no shell at all,
/// so it cannot run the script (<c>mc ilm import</c> reads the rules from stdin).
/// </summary>
public static class MinioImages
{
    public const string Server = "cgr.dev/chainguard/minio@sha256:f6ecf956e424c4c2e1fc441a1066a49bf6fc941712572799185bc9670a595990";
}

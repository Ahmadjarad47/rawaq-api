namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The cheap call of the readiness check (<see cref="Health.FileStoreHealthCheck"/>): it throws when the configured store cannot be used (the bucket is gone or refuses the API's user,
/// the folder is gone or read-only). Each store implements it with the least work that proves it answers.
/// </summary>
public interface IFileStoreProbe
{
    Task ProbeAsync(CancellationToken cancellationToken);
}

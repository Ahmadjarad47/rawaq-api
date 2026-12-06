namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>
/// Answers "does this user hold this permission now". Part 01 supplies the real implementation (cached in Redis);
/// the foundation default denies everything that needs a permission.
/// </summary>
public interface IPermissionResolver
{
    ValueTask<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken cancellationToken);
}

using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>Foundation default: nobody holds a permission until part 01 registers the real resolver.</summary>
public sealed class DenyAllPermissionResolver : IPermissionResolver
{
    public ValueTask<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        ValueTask.FromResult(false);
}

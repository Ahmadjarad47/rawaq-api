using Microsoft.EntityFrameworkCore;
using Rawaq.Domain.Auditing;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Abstractions.Data;

/// <summary>The query surface handlers use. Each part adds one <c>DbSet&lt;T&gt;</c> per aggregate.</summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }

    DbSet<Role> Roles { get; }

    DbSet<Session> Sessions { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    /// <summary>Read only: the audit log is written by the server (interceptor and <c>IAuditTrail</c>), never by handlers.</summary>
    DbSet<AuditLogEntry> AuditLog { get; }

    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
}

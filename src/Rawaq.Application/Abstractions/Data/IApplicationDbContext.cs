using Microsoft.EntityFrameworkCore;

namespace Rawaq.Application.Abstractions.Data;

/// <summary>The query surface handlers use. Each part adds one <c>DbSet&lt;T&gt;</c> per aggregate.</summary>
public interface IApplicationDbContext
{
    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
}

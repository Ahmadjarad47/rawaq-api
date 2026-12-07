using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Insights;

/// <summary><see cref="IRawSql"/> over the scoped context (<c>Database.SqlQueryRaw</c>): a null parameter is sent as <c>NULL</c>.</summary>
internal sealed class RawSql(ApplicationDbContext db) : IRawSql
{
    public Task<List<T>> QueryAsync<T>(string sql, object?[] parameters, CancellationToken cancellationToken) =>
        db.Database.SqlQueryRaw<T>(sql, [.. parameters.Select(p => p ?? DBNull.Value)]).ToListAsync(cancellationToken);
}

using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>Source <c>customers</c>: the customers that use a customer type (the pinned <c>type_kind</c>, <c>type</c> pair is indexed).</summary>
internal sealed class CustomerTypeUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "customers";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        if (target.Kind != LookupKinds.CustomerType)
        {
            return Task.FromResult(0);
        }

        var code = target.Code;
        return db.Customers.CountAsync(c => EF.Property<string>(c, "TypeKind") == LookupKinds.CustomerType && c.Type == code, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken) =>
        kind == LookupKinds.CustomerType
            ? await db.Customers.AsNoTracking().GroupBy(c => c.Type).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken)
            : new Dictionary<string, int>();
}

using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>R7 on the indexed <c>phone_digits</c> column (the btree index serves the exact match).</summary>
internal sealed class CustomerPhoneMatcher(IApplicationDbContext db) : ICustomerPhoneMatcher
{
    public async Task<Customer?> FindAsync(string phone, CancellationToken cancellationToken)
    {
        var candidates = PhoneKey.Candidates(phone);
        if (candidates.Count == 0)
        {
            return null;
        }

        return await db.Customers
            .Where(c => candidates.Contains(EF.Property<string>(c, "PhoneDigits")))
            .OrderBy(c => c.Status == CustomerStatus.Active ? 0 : 1)
            .ThenBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

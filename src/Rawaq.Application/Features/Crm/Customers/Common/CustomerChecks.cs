using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>The customer rule that needs the database: R3.</summary>
internal static class CustomerChecks
{
    /// <summary>
    /// R3: the type is a <c>customer-type</c> lookup; a new customer, or a customer whose type changes, needs an active one. A customer keeps
    /// the type it has even when it was switched off later.
    /// </summary>
    public static async Task<Result> EnsureTypeAsync(
        this IApplicationDbContext db, string type, string? currentType, CancellationToken cancellationToken)
    {
        var code = type.Trim();
        var found = await db.Lookups.AsNoTracking()
            .Where(l => l.Kind == LookupKinds.CustomerType && l.Code == code)
            .Select(l => new { l.Active })
            .FirstOrDefaultAsync(cancellationToken);

        if (found is null)
        {
            return CustomerErrors.TypeUnknown;
        }

        return !found.Active && currentType != code ? CustomerErrors.TypeInactive : Result.Success();
    }
}

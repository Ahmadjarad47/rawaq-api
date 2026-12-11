using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>
/// The one place a service ticket is made (R7, R9, R14), for the public door page and the admin alike: the next <c>SRV-YYYY-NNNNN</c> from the yearly counter, the in-warranty flag worked out from the door
/// (or, for a ticket on the whole order, from any of its doors), the <c>service</c> activity line. It adds the ticket without saving (the caller is a transactional command).
/// </summary>
internal sealed class ServiceTicketOpener(IApplicationDbContext db, INumberAllocator numbers, IActivityLog activity, IClock clock)
{
    private const string NumberScope = "service";

    /// <summary>R9: <c>today &lt;= warranty_ends_on</c> of the door; with no door, true when any door of the order is still under warranty.</summary>
    public async Task<bool> InWarrantyAsync(Guid orderId, Guid? doorUnitId, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        return doorUnitId is { } unitId
            ? await db.DoorUnits.AsNoTracking().AnyAsync(u => u.Id == unitId && u.WarrantyEndsOn >= today, cancellationToken)
            : await db.DoorUnits.AsNoTracking().AnyAsync(u => u.OrderId == orderId && u.WarrantyEndsOn >= today, cancellationToken);
    }

    public async Task<Result<ServiceTicket>> OpenAsync(
        TicketSource source, Guid orderId, string orderNo, Guid? doorUnitId, string? contactName, string? contactPhone, string? description, CancellationToken cancellationToken)
    {
        // Validate before a number is taken, so a refused request does not use one (the transaction would give it back anyway).
        if (ServiceTicket.Validate(contactName, contactPhone, description) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var inWarranty = await InWarrantyAsync(orderId, doorUnitId, cancellationToken);
        var today = clock.Today;
        var number = await numbers.NextAsync(NumberScope, (short)today.Year, cancellationToken);
        var created = ServiceTicket.Create(ServiceTicket.FormatNo(today.Year, number), source, orderId, doorUnitId, contactName, contactPhone, description, inWarranty);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.ServiceTickets.Add(created.Value);
        activity.Write(ActivityKind.Service, ActivityTexts.ServiceTicketCreated(created.Value.No, orderNo), new ActivitySubject("service-tickets", created.Value.Id, created.Value.No));
        return created.Value;
    }
}

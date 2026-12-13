using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Files;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>Source <c>attachments</c> for an order delete (spec 15 R13): the live attachments of the order (index <c>ix_attachments_owner</c>).</summary>
internal sealed class AttachmentsPerOrderCounter(IApplicationDbContext db) : IUsageCounter<Order>
{
    public string Source => "attachments";

    public Task<int> CountAsync(Order target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Attachments.CountAsync(a => a.OwnerType == AttachmentOwnerType.Order && a.OwnerId == id && a.DeletedAt == null, cancellationToken);
    }
}

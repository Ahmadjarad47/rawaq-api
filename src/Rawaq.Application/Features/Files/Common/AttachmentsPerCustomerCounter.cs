using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>Source <c>attachments</c> for a customer delete (spec 15 R13): the live attachments of the customer (index <c>ix_attachments_owner</c>).</summary>
internal sealed class AttachmentsPerCustomerCounter(IApplicationDbContext db) : IUsageCounter<Customer>
{
    public string Source => "attachments";

    public Task<int> CountAsync(Customer target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Attachments.CountAsync(a => a.OwnerType == AttachmentOwnerType.Customer && a.OwnerId == id && a.DeletedAt == null, cancellationToken);
    }
}

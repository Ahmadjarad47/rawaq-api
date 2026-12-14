using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Files;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>Source <c>attachments</c> for a contract project delete (spec 15 R13): the live attachments of the project (index <c>ix_attachments_owner</c>).</summary>
internal sealed class AttachmentsPerProjectCounter(IApplicationDbContext db) : IUsageCounter<ContractProject>
{
    public string Source => "attachments";

    public Task<int> CountAsync(ContractProject target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Attachments.CountAsync(a => a.OwnerType == AttachmentOwnerType.ContractProject && a.OwnerId == id && a.DeletedAt == null, cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>R14 (spec 15): when the settings ask for it, a delivery or installation job is done only with a live customer signature on it.</summary>
internal sealed class SignatureCompletionCheck(IApplicationDbContext db, IAttachments attachments) : IJobCompletionCheck
{
    public async Task<Result> CheckAsync(Job job, CancellationToken cancellationToken)
    {
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.RequireDeliverySignature, s.RequireInstallationSignature }).FirstAsync(cancellationToken);
        var required = job.Kind == TeamKind.Installation ? settings.RequireInstallationSignature : settings.RequireDeliverySignature;
        if (!required || await attachments.HasSignatureAsync(new AttachmentOwner(AttachmentOwnerType.Job, job.Id), SignerRole.Customer, cancellationToken))
        {
            return Result.Success();
        }

        return JobErrors.SignatureRequired;
    }
}

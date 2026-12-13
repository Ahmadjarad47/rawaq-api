using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>R3 and R17: whether the owner of an attachment exists (there is no foreign key), and the live attachments whose owner is gone.</summary>
internal static class OwnerLookup
{
    public static Task<bool> ExistsAsync(IApplicationDbContext db, AttachmentOwner owner, CancellationToken ct)
    {
        var id = owner.Id;
        return owner.Type switch
        {
            AttachmentOwnerType.Order => db.Orders.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.Job => db.Jobs.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.ServiceTicket => db.ServiceTickets.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.DoorUnit => db.DoorUnits.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.Survey => db.Surveys.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.SurveyOpening => db.Surveys.AnyAsync(x => x.Openings.Any(o => o.Id == id), ct),
            AttachmentOwnerType.Review => db.Reviews.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.Customer => db.Customers.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.Quote => db.Quotes.AnyAsync(x => x.Id == id, ct),
            AttachmentOwnerType.ContractProject => db.ContractProjects.AnyAsync(x => x.Id == id, ct),
            _ => Task.FromResult(false),
        };
    }

    /// <summary>R17: the live attachments whose owner no longer exists (a deleted job, ticket, survey, opening, quote; the protected owners are covered too).</summary>
    public static IQueryable<Attachment> Orphans(IApplicationDbContext db) =>
        db.Attachments.Where(a => a.DeletedAt == null && (
            (a.OwnerType == AttachmentOwnerType.Order && !db.Orders.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.Job && !db.Jobs.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.ServiceTicket && !db.ServiceTickets.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.DoorUnit && !db.DoorUnits.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.Survey && !db.Surveys.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.SurveyOpening && !db.Surveys.SelectMany(s => s.Openings).Any(o => o.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.Review && !db.Reviews.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.Customer && !db.Customers.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.Quote && !db.Quotes.Any(x => x.Id == a.OwnerId))
            || (a.OwnerType == AttachmentOwnerType.ContractProject && !db.ContractProjects.Any(x => x.Id == a.OwnerId))));
}

using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>Reads attachments as <see cref="AttachmentResponse"/> with the name of the member of staff who uploaded them.</summary>
internal static class AttachmentReader
{
    public static async Task<IReadOnlyList<AttachmentResponse>> ListAsync(IApplicationDbContext db, IQueryable<Attachment> source, CancellationToken ct) =>
        await (from a in source.AsNoTracking()
               join u in db.Users.AsNoTracking() on a.CreatedBy equals (Guid?)u.Id into users
               from u in users.DefaultIfEmpty()
               orderby a.CreatedAt, a.Id
               select new AttachmentResponse(
                   a.Id, a.OwnerType, a.OwnerId, a.Kind, a.Source, a.OriginalName, a.ContentType, a.Size, a.Width, a.Height, a.Caption, a.ThumbnailKey != null,
                   a.SignerName != null ? new AttachmentSignerResponse(a.SignerName, a.SignerRole!.Value, a.SignedAt!.Value) : null,
                   a.CreatedAt, a.CreatedBy, u != null ? u.Name : null, a.Version)).ToListAsync(ct);

    public static async Task<AttachmentResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken ct) =>
        await ListAsync(db, db.Attachments.Where(a => a.Id == id && a.DeletedAt == null), ct) is [var one, ..] ? one : null;
}

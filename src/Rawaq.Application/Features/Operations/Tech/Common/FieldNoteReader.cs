using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>The field notes of a job or a visit, newest first, up to 50 (spec 17 R4, R8); <c>Mine</c> for the caller's.</summary>
internal static class FieldNoteReader
{
    public const int Max = 50;

    public static FieldNoteResponse ToResponse(FieldNote n, Guid me) => new(n.Id, n.Text, n.AuthorName, n.CreatedAt, n.AuthorId == me);

    public static async Task<IReadOnlyList<FieldNoteResponse>> ForJobAsync(IApplicationDbContext db, Guid jobId, Guid me, CancellationToken cancellationToken) =>
        Map(await db.FieldNotes.AsNoTracking().Where(n => n.JobId == jobId).OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(Max).ToListAsync(cancellationToken), me);

    public static async Task<IReadOnlyList<FieldNoteResponse>> ForTicketAsync(IApplicationDbContext db, Guid ticketId, Guid me, CancellationToken cancellationToken) =>
        Map(await db.FieldNotes.AsNoTracking().Where(n => n.TicketId == ticketId).OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(Max).ToListAsync(cancellationToken), me);

    private static List<FieldNoteResponse> Map(List<FieldNote> notes, Guid me) => [.. notes.Select(n => ToResponse(n, me))];
}

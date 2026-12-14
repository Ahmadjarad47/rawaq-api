using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>Spec 17 R6, R7: adds a field note in the caller's name, saves it with its idempotency key, and answers the note an earlier request with the same key made.</summary>
internal sealed class FieldNoteWriter(IApplicationDbContext db, IUnitOfWork unitOfWork, TechScope scope, TechKeys keys, IClock clock)
{
    public async Task<Result<FieldNote>> AddAsync(Guid? jobId, Guid? ticketId, string? text, CancellationToken cancellationToken)
    {
        var me = scope.UserId;
        var author = await db.Users.AsNoTracking().Where(u => u.Id == me).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken);
        var created = FieldNote.Create(jobId, ticketId, me, author, text, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.FieldNotes.Add(created.Value);
        return created.Value;
    }

    public async Task<Result<TechWrite<FieldNoteResponse>>> SaveAsync(FieldNote note, Guid? key, string operation, Guid targetId, CancellationToken cancellationToken)
    {
        keys.Record(key, scope.UserId, operation, targetId, note.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new TechWrite<FieldNoteResponse>(FieldNoteReader.ToResponse(note, scope.UserId), false);
    }

    public async Task<Result<TechWrite<FieldNoteResponse>>> ReplayAsync(TechRequest earlier, CancellationToken cancellationToken)
    {
        var note = await db.FieldNotes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == earlier.ResultId, cancellationToken)
            ?? throw new InvalidOperationException("The note of a recorded key is missing.");
        return new TechWrite<FieldNoteResponse>(FieldNoteReader.ToResponse(note, scope.UserId), true);
    }
}

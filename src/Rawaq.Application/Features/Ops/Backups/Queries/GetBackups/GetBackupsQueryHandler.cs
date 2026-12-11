using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Ops.Backups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Ops;

namespace Rawaq.Application.Features.Ops.Backups.Queries.GetBackups;

internal sealed class GetBackupsQueryHandler(IApplicationDbContext db, IClock clock, BackupThresholds thresholds) : IQueryHandler<GetBackupsQuery, BackupsResponse>
{
    public async ValueTask<Result<BackupsResponse>> Handle(GetBackupsQuery query, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(query.Take, 1, 100);
        var snapshot = await BackupSnapshot.LoadAsync(db, cancellationToken);
        var runs = await db.BackupRuns.AsNoTracking()
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        var status = snapshot.Evaluate(clock.UtcNow, thresholds) switch
        {
            BackupHealth.Ok => "ok",
            BackupHealth.Failing => "failing",
            _ => "stale",
        };

        return new BackupsResponse(
            Summary(snapshot.LastBackup),
            Summary(snapshot.LastOffsite),
            Summary(snapshot.LastRestoreTest),
            status,
            [.. runs.Select(r => new BackupRunResponse(r.Id, r.Kind, r.StartedAt, r.FinishedAt, r.Ok, r.File, r.SizeBytes, r.Sha256, r.Message))]);
    }

    private static BackupRunSummary? Summary(BackupRun? run) => run is null ? null : new BackupRunSummary(run.At, run.Ok, run.SizeBytes, run.File);
}

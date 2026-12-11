using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Ops.Backups.Common;

namespace Rawaq.Application.Features.Ops.Backups.Queries.GetBackups;

/// <summary>Spec 26 section 2.9: the latest result of each kind, the status and the newest <c>Take</c> runs (1 to 100, 20 when not given). Never cached: it is what an operator checks after a backup.</summary>
public sealed record GetBackupsQuery(int Take) : IQuery<BackupsResponse>;

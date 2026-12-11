using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>The morning digest of a day: the loudest severity of its blocks and the blocks in order. Empty blocks mean a quiet day (R18).</summary>
public sealed record DigestResponse(DateOnly Day, NotificationSeverity Severity, IReadOnlyList<DigestBlock> Blocks);

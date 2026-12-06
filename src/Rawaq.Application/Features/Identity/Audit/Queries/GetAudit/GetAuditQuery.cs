using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Identity.Audit.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.GetAudit;

/// <summary>A cursor page of the audit log, newest first. Never cached (it only grows).</summary>
public sealed record GetAuditQuery(AuditFilter Filter, string? After, int? Limit) : IQuery<CursorPage<AuditEntryResponse>>;

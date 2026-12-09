using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Identity.Audit.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.ExportAudit;

/// <summary>The filtered audit log as a CSV file; <c>from</c> and <c>to</c> are required, at most 10000 rows.</summary>
public sealed record ExportAuditQuery(AuditFilter Filter, string? Format = null) : IQuery<ExportFile>;

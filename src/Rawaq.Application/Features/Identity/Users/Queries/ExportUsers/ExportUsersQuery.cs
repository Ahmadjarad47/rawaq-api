using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.ExportUsers;

/// <summary>The users list (same filters) as a CSV file, at most 10000 rows.</summary>
public sealed record ExportUsersQuery(UserFilter Filter, string? Format = null) : IQuery<ExportFile>;

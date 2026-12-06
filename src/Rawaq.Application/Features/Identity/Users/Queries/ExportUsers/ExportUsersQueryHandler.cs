using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.ExportUsers;

internal sealed class ExportUsersQueryHandler(IApplicationDbContext db) : IQueryHandler<ExportUsersQuery, CsvFile>
{
    private const int MaxRows = 10_000;

    private static readonly string[] Header =
        ["المستخدم", "الاسم بالإنجليزية", "البريد الإلكتروني", "الهاتف", "الدور", "الحالة", "القسم", "المسمى الوظيفي", "آخر دخول", "التحقق بخطوتين"];

    public async ValueTask<Result<CsvFile>> Handle(ExportUsersQuery query, CancellationToken cancellationToken)
    {
        var users = await db.Users.AsNoTracking().Apply(query.Filter).Take(MaxRows)
            .Select(u => new { u.Name, u.NameEn, u.Email, u.Phone, RoleName = u.Role.Name, u.Status, u.Department, u.JobTitle, u.LastLoginAt, u.MfaEnabled })
            .ToListAsync(cancellationToken);

        var rows = users.Select(u => (IReadOnlyList<string?>)
        [
            u.Name,
            u.NameEn,
            u.Email,
            u.Phone,
            u.RoleName,
            JsonNamingPolicy.KebabCaseLower.ConvertName(u.Status.ToString()),
            u.Department,
            u.JobTitle,
            u.LastLoginAt?.ToString("O", CultureInfo.InvariantCulture),
            u.MfaEnabled ? "Y" : "N",
        ]);
        return CsvBuilder.Build("users.csv", Header, rows);
    }
}

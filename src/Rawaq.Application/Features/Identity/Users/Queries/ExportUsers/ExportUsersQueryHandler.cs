using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Queries.ExportUsers;

internal sealed class ExportUsersQueryHandler(IApplicationDbContext db, ExportFileBuilder files) : IQueryHandler<ExportUsersQuery, ExportFile>
{
    private const int MaxRows = 10_000;

    private static readonly ExportColumn[] Columns =
    [
        new("المستخدم", "المستخدم", ExportColumnType.Text),
        new("الاسم بالإنجليزية", "الاسم بالإنجليزية", ExportColumnType.Text),
        new("البريد الإلكتروني", "البريد الإلكتروني", ExportColumnType.Text),
        new("الهاتف", "الهاتف", ExportColumnType.Text),
        new("الدور", "الدور", ExportColumnType.Text),
        new("الحالة", "الحالة", ExportColumnType.Status),
        new("القسم", "القسم", ExportColumnType.Text),
        new("المسمى الوظيفي", "المسمى الوظيفي", ExportColumnType.Text),
        new("آخر دخول", "آخر دخول", ExportColumnType.DateTime),
        new("التحقق بخطوتين", "التحقق بخطوتين", ExportColumnType.Text),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportUsersQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var users = await db.Users.AsNoTracking().Apply(query.Filter).Take(MaxRows)
            .Select(u => new { u.Name, u.NameEn, u.Email, u.Phone, RoleName = u.Role.Name, u.Status, u.Department, u.JobTitle, u.LastLoginAt, u.MfaEnabled })
            .ToListAsync(cancellationToken);

        var rows = users.Select(u => (IReadOnlyList<object?>)
        [
            u.Name,
            u.NameEn,
            u.Email,
            u.Phone,
            u.RoleName,
            Status(u.Status),
            u.Department,
            u.JobTitle,
            u.LastLoginAt,
            u.MfaEnabled ? "Y" : "N",
        ]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(("الحالة", f.Status is { } s ? Key(s) : null), ("القسم", f.Department), ("بحث", f.Q));
        return await files.BuildAsync(format.Value, "users", new ExportTable("تقرير المستخدمين", filters, Columns, rows), cancellationToken);
    }

    private static string Key(UserStatus status) => JsonNamingPolicy.KebabCaseLower.ConvertName(status.ToString());

    private static ExportStatus Status(UserStatus status) => status switch
    {
        UserStatus.Active => new(Key(status), "نشط", ExportTone.Ok),
        UserStatus.Invited => new(Key(status), "مدعو", ExportTone.Info),
        UserStatus.Suspended => new(Key(status), "موقوف", ExportTone.Warn),
        _ => new(Key(status), "مقفل", ExportTone.Bad),
    };
}

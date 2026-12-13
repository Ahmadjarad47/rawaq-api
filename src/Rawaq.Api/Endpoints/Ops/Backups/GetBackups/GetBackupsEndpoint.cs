using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Ops.Backups.Queries.GetBackups;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Ops.Backups.GetBackups;

internal sealed class GetBackupsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("ops/backups", async (int? take, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetBackupsQuery(take ?? 20), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupView)
            .WithTags(OpsTags.Backups)
            .WithSummary("حالة النسخ الاحتياطي (setup.view): take (1 إلى 100، الافتراضي 20)")
            .WithDescription("{ lastBackup, lastOffsite, lastRestoreTest, status, runs }. كل واحد من الثلاثة الأولى { at, ok, sizeBytes, file } أو null. status: ok أو stale (ما في نسخة ناجحة حديثة أو اختبار الاسترجاع متأخر أو ما انسجّل شي) أو failing (آخر نسخة أو رفع أو اختبار استرجاع فشل). قراءة فقط: النسخ والاسترجاع من السيرفر بالسكربتات. بدون تخزين مؤقت.");
}

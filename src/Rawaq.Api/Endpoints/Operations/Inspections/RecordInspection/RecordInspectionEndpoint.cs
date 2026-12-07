using Mediator;
using Rawaq.Api.Endpoints.Operations.Inspections.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Inspections.Commands.RecordInspection;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Inspections.RecordInspection;

internal sealed class RecordInspectionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("inspections", async (InspectionRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RecordInspectionCommand(r.OrderId, r.Date, r.Inspector, r.Outcome, r.Notes, r.Results), ct))
                    .ToCreatedETagResult(response, v => v.Inspection.Version, v => "/api/v1/inspections/" + v.Inspection.Id))
            .RequireAuthorization(Permissions.QualityCreate)
            .WithTags(OperationsTags.Inspections)
            .WithSummary("تسجيل فحص جودة (quality.create): للطلب الفعّال في المرحلة 2 فقط، وينقل الطلب لمرحلة النتيجة بنفس المعاملة (pass ← 3، rework ← 1، reject يبقى 2)")
            .WithDescription("201 { inspection, order:{id, stage, status, version} }. outcome اختياري (0 عيوب pass، 1-2 rework، أكثر reject)، defectsCount من الخادم. 409 Inspection.OrderNotInQuality، 400 Inspection.NoResults / UnknownItem / DuplicateItem / InspectorInvalid / NotesInvalid / DateInvalid، 422 Inspection.OrderNotFound. الفحص لا يُعدَّل ولا يُحذف. نشاط quality وstage، أحداث inspections وorders.");
}

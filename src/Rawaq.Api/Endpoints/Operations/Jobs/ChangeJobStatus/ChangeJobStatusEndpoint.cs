using Mediator;
using Rawaq.Api.Endpoints.Operations.Jobs.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Commands.ChangeJobStatus;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.ChangeJobStatus;

internal sealed class ChangeJobStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("jobs/{id:guid}/status", async (Guid id, JobStatusRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ChangeJobStatusCommand(id, r.Status, version), ct)).ToETagResult(http.Response, v => v.Job.Version))
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("تغيير حالة مهمة (delivery.edit، If-Match): planned وon-the-way وdone وfailed. done ينقل الطلب (توصيل ← 4، تركيب ← 5) بنفس المعاملة إن كان خلفها")
            .WithDescription("200 { job, order: {id, stage, status, version} | null } (order عند تغيّر مرحلة الطلب فقط). 409 Job.InvalidTransition (done نهائية، planned⇄on-the-way، failed←planned فقط) / Job.OrderCancelled (طلب ملغى إلا failed) / Job.AlreadyScheduled (إعادة جدولة مع وجود مهمة قائمة أخرى). نشاط stage وdelivery.");
}

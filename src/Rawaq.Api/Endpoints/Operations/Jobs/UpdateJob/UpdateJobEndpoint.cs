using Mediator;
using Rawaq.Api.Endpoints.Operations.Jobs.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Commands.UpdateJob;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.UpdateJob;

internal sealed class UpdateJobEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("jobs/{id:guid}", async (Guid id, JobRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateJobCommand(id, r.TeamId, r.Date, r.Window, r.Address, r.Notes, version), ct)).ToETagResult(http.Response, j => j.Version))
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("تعديل مهمة (delivery.edit، If-Match): الفريق والتاريخ والفترة والعنوان والملاحظات لغير المنجزة")
            .WithDescription("409 Job.NotEditable (منجزة). 400 Job.KindMismatch (فريق من نوع آخر). 422 Job.Weekend / TeamNotFound / TeamInactive.");
}

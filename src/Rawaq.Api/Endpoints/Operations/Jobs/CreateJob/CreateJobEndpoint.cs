using Mediator;
using Rawaq.Api.Endpoints.Operations.Jobs.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Commands.CreateJob;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.CreateJob;

internal sealed class CreateJobEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("jobs", async (JobRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateJobCommand(r.OrderId, r.TeamId, r.Kind, r.Date, r.Window, r.Address, r.Notes), ct))
                    .ToCreatedETagResult(response, j => j.Version, j => "/api/v1/jobs/" + j.Id))
            .RequireAuthorization(Permissions.DeliveryCreate)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("جدولة مهمة توصيل أو تركيب (delivery.create): الحالة planned، النوع من الفريق، العنوان افتراضياً موقع الطلب")
            .WithDescription("400 Job.KindMismatch / AddressInvalid / NotesInvalid. 422 Job.Weekend (جمعة أو سبت) / TeamNotFound / TeamInactive / OrderNotFound. 409 Job.OrderNotReady (الطلب فعّال ومرحلته 3 للتوصيل و4 للتركيب) / Job.AlreadyScheduled (مهمة قائمة غير فاشلة من النوع نفسه، حتى مع طلبين متزامنين).");
}

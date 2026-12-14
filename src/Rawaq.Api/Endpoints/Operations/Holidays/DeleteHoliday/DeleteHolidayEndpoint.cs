using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Holidays.Commands.DeleteHoliday;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Holidays.DeleteHoliday;

internal sealed class DeleteHolidayEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("holidays/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteHolidayCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Calendar)
            .WithSummary("حذف عطلة رسمية (delivery.edit، If-Match)")
            .WithDescription("204. المهام بذلك اليوم تبقى. 404 Holiday.NotFound.");
}

using Mediator;
using Rawaq.Api.Endpoints.Operations.Holidays.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Holidays.Commands.CreateHoliday;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Holidays.CreateHoliday;

internal sealed class CreateHolidayEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("holidays", async (HolidayRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateHolidayCommand(r.Date, r.Name, r.NameEn), ct)).ToCreatedETagResult(response, h => h.Version, h => "/api/v1/holidays?from=" + h.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)))
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Calendar)
            .WithSummary("عطلة رسمية جديدة (delivery.edit): date وname وnameEn")
            .WithDescription("عطلة وحدة لكل يوم: 409 Holiday.Duplicate. 400 Holiday.DateInvalid / NameInvalid. 201 مع ETag.");
}

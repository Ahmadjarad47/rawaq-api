using Mediator;
using Rawaq.Api.Endpoints.Operations.Surveys.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.UpdateSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.UpdateSurvey;

internal sealed class UpdateSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("surveys/{id:guid}", async (Guid id, SurveyRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(
                        new UpdateSurveyCommand(id, r.ClientId, r.CustomerId, r.QuoteId, r.ContactName, r.Phone, r.Address, r.City, r.VisitDate, r.TeamId, r.Surveyor, r.Notes, r.Openings, version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("تعديل قياس مسودة (quotes.edit، If-Match): استبدال كامل للرأس والفتحات")
            .WithDescription("فتحة بـ clientId موجود تُحدَّث، الناقصة تُحذف، الجديدة تُضاف. 409 Survey.NotEditable لغير المسودة. نفس أخطاء الإنشاء.");
}

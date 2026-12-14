using Mediator;
using Rawaq.Api.Endpoints.Operations.Surveys.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.CreateTechSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.CreateTechSurvey;

internal sealed class CreateTechSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/surveys", async (SurveyRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(
                    new CreateTechSurveyCommand(r.ClientId, r.CustomerId, r.QuoteId, r.ContactName, r.Phone, r.Address, r.City, r.VisitDate, r.TeamId, r.Surveyor, r.Notes, r.Openings), ct);
                if (result.IsFailure)
                {
                    return result.Error.ToProblem();
                }

                var survey = result.Value.Survey;
                response.SetETag(survey.Version);
                return result.Value.IsNew ? Results.Created("/api/v1/tech/surveys/" + survey.Id, survey) : Results.Ok(survey);
            })
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: قياس جديد (delivery.edit)، idempotent بـ clientId (21 R4)")
            .WithDescription("جسم 21. 201 + Location + ETag، أو 200 لنفس clientId. الفريق لازم من فرقي (422 Tech.TeamNotYours)؛ بدونه ← أول فريق إلي، والفني الفاضي ← اسمي. باقي أخطاء 21.");
}

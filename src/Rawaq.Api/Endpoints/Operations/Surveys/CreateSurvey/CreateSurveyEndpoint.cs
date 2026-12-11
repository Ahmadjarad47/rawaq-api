using Mediator;
using Rawaq.Api.Endpoints.Operations.Surveys.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.CreateSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.CreateSurvey;

internal sealed class CreateSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("surveys", async (SurveyRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(
                    new CreateSurveyCommand(r.ClientId, r.CustomerId, r.QuoteId, r.ContactName, r.Phone, r.Address, r.City, r.VisitDate, r.TeamId, r.Surveyor, r.Notes, r.Openings), ct);
                if (result.IsFailure)
                {
                    return result.Error.ToProblem();
                }

                // R4: a retry of a known client id is the same survey again (200, no Location); a new one is 201.
                var survey = result.Value.Survey;
                response.SetETag(survey.Version);
                return result.Value.IsNew ? Results.Created("/api/v1/surveys/" + survey.Id, survey) : Results.Ok(survey);
            })
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("قياس ميداني جديد (quotes.edit): مسودة برقم SRV-YYYY-NNNNN. clientId يجعل الإنشاء idempotent")
            .WithDescription("201 + Location + ETag، أو 200 بنفس القياس إذا clientId مكرر لنفس المستخدم (Survey.ClientIdTaken 409 لمستخدم آخر). الاسم والهاتف والمدينة تُعبّأ من العميل أو العرض إذا غابت. 400 Survey.Invalid مع failedRules، أو أخطاء حقول openings[i].width. 422 Survey.CustomerNotFound / QuoteNotFound / TeamNotFound / ProductNotFound / ColorNotOffered / AccessoryNotAllowed.");
}

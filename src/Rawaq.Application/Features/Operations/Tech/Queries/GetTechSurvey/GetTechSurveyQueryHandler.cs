using ISender = Mediator.ISender;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurvey;

internal sealed class GetTechSurveyQueryHandler(TechScope scope, ISender sender) : IQueryHandler<GetTechSurveyQuery, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(GetTechSurveyQuery query, CancellationToken cancellationToken) =>
        await scope.OwnsSurveyAsync(query.Id, cancellationToken)
            ? await sender.Send(new GetSurveyByIdQuery(query.Id), cancellationToken)
            : SurveyErrors.NotFound;
}

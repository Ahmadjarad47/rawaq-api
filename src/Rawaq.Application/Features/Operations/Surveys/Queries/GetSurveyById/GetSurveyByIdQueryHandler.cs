using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;

internal sealed class GetSurveyByIdQueryHandler(IApplicationDbContext db, IMasterDataReader master) : IQueryHandler<GetSurveyByIdQuery, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(GetSurveyByIdQuery query, CancellationToken cancellationToken) =>
        await SurveyReader.LoadAsync(db, master, query.Id, cancellationToken) is { } survey ? survey : SurveyErrors.NotFound;
}

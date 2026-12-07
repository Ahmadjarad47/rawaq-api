using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspectionById;

internal sealed class GetInspectionByIdQueryHandler(IApplicationDbContext db, IMasterDataReader masterData) : IQueryHandler<GetInspectionByIdQuery, InspectionResponse>
{
    public async ValueTask<Result<InspectionResponse>> Handle(GetInspectionByIdQuery query, CancellationToken cancellationToken)
    {
        var inspection = await InspectionReader.LoadAsync(db, masterData, query.Id, cancellationToken);
        return inspection is null ? InspectionErrors.NotFound : inspection;
    }
}

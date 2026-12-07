using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobById;

internal sealed class GetJobByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetJobByIdQuery, JobResponse>
{
    public async ValueTask<Result<JobResponse>> Handle(GetJobByIdQuery query, CancellationToken cancellationToken)
    {
        var job = await JobReader.LoadAsync(db, query.Id, cancellationToken);
        return job is null ? JobErrors.NotFound : job;
    }
}

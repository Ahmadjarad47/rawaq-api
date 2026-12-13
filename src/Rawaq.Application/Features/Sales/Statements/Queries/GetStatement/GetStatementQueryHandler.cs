using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatement;

internal sealed class GetStatementQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetStatementQuery, StatementResponse>
{
    public async ValueTask<Result<StatementResponse>> Handle(GetStatementQuery query, CancellationToken cancellationToken)
    {
        var f = query.Filter;
        var range = StatementRange.Resolve(f.From, f.To, clock.Today);
        if (range.IsFailure)
        {
            return range.Error;
        }

        return await StatementBuilder.BuildAsync(db, f.CustomerId, range.Value.From, range.Value.To, f.ProjectId, cancellationToken);
    }
}

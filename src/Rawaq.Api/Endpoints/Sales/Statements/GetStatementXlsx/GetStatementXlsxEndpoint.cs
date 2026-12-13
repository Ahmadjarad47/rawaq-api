using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Application.Features.Sales.Statements.Queries.GetStatementXlsx;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Statements.GetStatementXlsx;

internal sealed class GetStatementXlsxEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}/statement.xlsx", async (Guid id, DateOnly? from, DateOnly? to, Guid? projectId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStatementXlsxQuery(new StatementFilter(id, from, to, projectId)), ct)).ToExportResult())
            .RequireAuthorization(Permissions.OrdersExport)
            .WithTags(SalesTags.Statements)
            .WithSummary("كشف الحساب Excel (orders.export): شيتان، الحركات (رصيد جاري بمعادلة) والملخص")
            .WithDescription("statement-<customer>-YYYY-MM-DD.xlsx، من اليمين لليسار، صف عنوان فحمي، رأس مجمّد مع فلتر، المبالغ أرقام #,##0.000، التواريخ حقيقية، SUBTOTAL بالملخص.");
}

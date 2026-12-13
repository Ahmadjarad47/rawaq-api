using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Application.Features.Sales.Statements.Queries.GetStatement;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Statements.GetStatement;

internal sealed class GetStatementEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}/statement", async (Guid id, DateOnly? from, DateOnly? to, Guid? projectId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStatementQuery(new StatementFilter(id, from, to, projectId)), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Statements)
            .WithSummary("كشف حساب عميل (orders.view): from وto (الافتراضي آخر 12 شهر، أقصى 5 سنين) وprojectId اختياري")
            .WithDescription("{ customer, project, from, to, opening, rows: [{date, kind: invoice|payment|retention-release, ref, orderNo, projectNo, phase, debit, credit, balance}], uninvoiced: [{orderNo, orderDate, projectNo, phase, total, paid}], summary: {invoiced, paid, retentionHeld, dueNow, closing} }. المدين فاتورة الطلب غير الملغي، الدائن دفعة. 400 Statement.RangeInvalid.");
}

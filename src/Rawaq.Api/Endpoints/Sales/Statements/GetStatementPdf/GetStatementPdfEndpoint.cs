using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Application.Features.Sales.Statements.Queries.GetStatementPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Statements.GetStatementPdf;

internal sealed class GetStatementPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}/statement.pdf", async (Guid id, DateOnly? from, DateOnly? to, Guid? projectId, string? lang, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStatementPdfQuery(new StatementFilter(id, from, to, projectId), lang), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Statements)
            .WithSummary("كشف الحساب PDF (orders.view): نفس فلاتر الكشف مع lang=ar|en، inline")
            .WithDescription("statement-<customer>-YYYY-MM-DD.pdf. lang غير ar/en 400 Document.InvalidLang، فترة غير صالحة 400 Statement.RangeInvalid.");
}

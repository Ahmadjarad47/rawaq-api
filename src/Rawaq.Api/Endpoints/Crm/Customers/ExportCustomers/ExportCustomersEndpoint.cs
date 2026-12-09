using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Crm.Customers.Queries.ExportCustomers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.ExportCustomers;

internal sealed class ExportCustomersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/export", async (string? q, string? type, string? status, string? sort, string? format, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportCustomersQuery(new CustomerFilter(q, type, status, sort), format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.CustomersExport)
            .WithTags(CrmTags.Customers)
            .WithSummary("تصدير العملاء CSV أو Excel (format=xlsx) (customers.export) بنفس فلاتر القائمة، حد 50,000 صف");
}

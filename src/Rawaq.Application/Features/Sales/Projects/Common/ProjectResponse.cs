using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>One project with its totals, its retention and its orders (the phases, oldest first). <c>Version</c> is the ETag.</summary>
public sealed record ProjectResponse(
    Guid Id,
    string No,
    string Name,
    Guid CustomerId,
    string CustomerName,
    string Site,
    ProjectStatus Status,
    string? Notes,
    DateOnly? ExpectedHandover,
    DateOnly? HandedOverOn,
    int OrdersCount,
    decimal Total,
    decimal Invoiced,
    decimal Paid,
    decimal Due,
    ProjectRetention Retention,
    IReadOnlyList<ProjectOrderRow> Orders,
    DateTimeOffset CreatedAt,
    uint Version);

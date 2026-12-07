using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>One customer, for the detail screen and after a save.</summary>
public sealed record CustomerResponse(
    Guid Id,
    string Name,
    string Type,
    string Phone,
    string? Email,
    string? City,
    CustomerStatus Status,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    uint Version);

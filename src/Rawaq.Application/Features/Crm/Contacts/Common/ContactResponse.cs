namespace Rawaq.Application.Features.Crm.Contacts.Common;

/// <summary>One contact book entry, for the detail screen and after a save.</summary>
public sealed record ContactResponse(
    Guid Id,
    string Name,
    string Phone,
    string? Role,
    string? Company,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    uint Version);

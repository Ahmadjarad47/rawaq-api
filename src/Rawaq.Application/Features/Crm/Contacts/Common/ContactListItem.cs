namespace Rawaq.Application.Features.Crm.Contacts.Common;

/// <summary>A row of the contact book list.</summary>
public sealed record ContactListItem(
    Guid Id,
    string Name,
    string Phone,
    string? Role,
    string? Company,
    string? Notes,
    DateTimeOffset CreatedAt,
    uint Version);

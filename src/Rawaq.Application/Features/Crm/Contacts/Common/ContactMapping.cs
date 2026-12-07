using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Common;

internal static class ContactMapping
{
    public static ContactResponse ToResponse(this Contact c) => new(
        c.Id, c.Name, c.Phone, c.Role, c.Company, c.Notes, c.CreatedAt, c.UpdatedAt, c.Version);
}

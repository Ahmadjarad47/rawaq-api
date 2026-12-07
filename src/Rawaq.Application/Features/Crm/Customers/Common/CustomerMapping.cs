using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

internal static class CustomerMapping
{
    public static CustomerResponse ToResponse(this Customer c) => new(
        c.Id, c.Name, c.Type, c.Phone, c.Email, c.City, c.Status, c.Notes, c.CreatedAt, c.UpdatedAt, c.Version);
}

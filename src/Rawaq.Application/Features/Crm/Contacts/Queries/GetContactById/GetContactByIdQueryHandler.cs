using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.GetContactById;

internal sealed class GetContactByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetContactByIdQuery, ContactResponse>
{
    public async ValueTask<Result<ContactResponse>> Handle(GetContactByIdQuery query, CancellationToken cancellationToken)
    {
        var contact = await db.Contacts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == query.Id, cancellationToken);
        return contact is null ? ContactErrors.NotFound : contact.ToResponse();
    }
}

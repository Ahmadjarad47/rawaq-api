using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.UpdateContact;

internal sealed class UpdateContactCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateContactCommand, ContactResponse>
{
    public async ValueTask<Result<ContactResponse>> Handle(UpdateContactCommand command, CancellationToken cancellationToken)
    {
        var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (contact is null)
        {
            return ContactErrors.NotFound;
        }

        if (!contact.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (contact.Update(new ContactDraft(command.Name, command.Phone, command.Role, command.Company, command.Notes)) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return contact.ToResponse();
    }
}

using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.CreateContact;

internal sealed class CreateContactCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateContactCommand, ContactResponse>
{
    public async ValueTask<Result<ContactResponse>> Handle(CreateContactCommand command, CancellationToken cancellationToken)
    {
        var created = Contact.Create(new ContactDraft(command.Name, command.Phone, command.Role, command.Company, command.Notes));
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Contacts.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}

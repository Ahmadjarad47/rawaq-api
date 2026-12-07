using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.DeleteContact;

internal sealed class DeleteContactCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteContactCommand>
{
    public async ValueTask<Result> Handle(DeleteContactCommand command, CancellationToken cancellationToken)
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

        db.Contacts.Remove(contact);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

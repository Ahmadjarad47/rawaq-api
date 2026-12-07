using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateCustomerCommand, CustomerResponse>
{
    public async ValueTask<Result<CustomerResponse>> Handle(UpdateCustomerCommand command, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        if (!customer.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var draft = new CustomerDraft(
            command.Name, command.Type, command.Phone, command.Email, command.City, command.Status ?? customer.Status, command.Notes);
        if (Customer.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureTypeAsync(draft.Type, customer.Type, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (customer.Update(draft) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToResponse();
    }
}

using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IActivityLog activity)
    : ICommandHandler<CreateCustomerCommand, CustomerResponse>
{
    public async ValueTask<Result<CustomerResponse>> Handle(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var draft = new CustomerDraft(
            command.Name, command.Type, command.Phone, command.Email, command.City, command.Status ?? CustomerStatus.Active, command.Notes);
        var created = Customer.Create(draft);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.EnsureTypeAsync(draft.Type, null, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var customer = created.Value;
        db.Customers.Add(customer);
        activity.Write(ActivityKind.Customer, ActivityTexts.CustomerCreated(customer.Name), new ActivitySubject("customers", customer.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToResponse();
    }
}

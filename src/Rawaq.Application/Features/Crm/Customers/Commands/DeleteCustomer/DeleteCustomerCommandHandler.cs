using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Commands.DeleteCustomer;

internal sealed class DeleteCustomerCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IEnumerable<IUsageCounter<Customer>> counters) : ICommandHandler<DeleteCustomerCommand>
{
    public async ValueTask<Result> Handle(DeleteCustomerCommand command, CancellationToken cancellationToken)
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

        var usage = await UsageCollector.CollectAsync(counters, customer, cancellationToken);
        if (usage.Count > 0)
        {
            return CustomerErrors.InUse(usage);
        }

        db.Customers.Remove(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

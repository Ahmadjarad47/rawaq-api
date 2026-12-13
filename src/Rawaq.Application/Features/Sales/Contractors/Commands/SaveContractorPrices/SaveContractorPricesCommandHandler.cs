using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Contractors.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorPrices;

internal sealed class SaveContractorPricesCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock, IUserContext user)
    : ICommandHandler<SaveContractorPricesCommand, ContractorResponse>
{
    public async ValueTask<Result<ContractorResponse>> Handle(SaveContractorPricesCommand command, CancellationToken cancellationToken)
    {
        var prices = command.Prices ?? [];
        if (prices.Count > ContractorPrice.MaxLines
            || prices.Select(p => p.ProductId).Distinct().Count() != prices.Count
            || prices.Any(p => p.ProductId == Guid.Empty || !ContractorPrice.IsValidPrice(p.UnitPrice)))
        {
            return ContractorErrors.PriceInvalid;
        }

        if (!await db.Customers.AnyAsync(c => c.Id == command.CustomerId, cancellationToken))
        {
            return CustomerErrors.NotFound;
        }

        var ids = prices.Select(p => p.ProductId).ToList();
        if (await db.Products.CountAsync(p => ids.Contains(p.Id), cancellationToken) != ids.Count)
        {
            return ContractorErrors.ProductNotFound;
        }

        await locks.AcquireAsync("contractor:" + command.CustomerId.ToString("N"), cancellationToken);
        var terms = await db.ContractorTerms.FirstOrDefaultAsync(t => t.Id == command.CustomerId, cancellationToken);
        if (terms is null)
        {
            if (command.ExpectedVersion is not null)
            {
                return Error.StaleVersion;
            }

            terms = ContractorTerms.Create(command.CustomerId, new ContractorTermsDraft(0m, 0m, 0, null)).Value;
            db.ContractorTerms.Add(terms);
        }
        else
        {
            if (command.ExpectedVersion is not { } expected)
            {
                return Error.MissingVersion;
            }

            if (!terms.HasVersion(expected))
            {
                return Error.StaleVersion;
            }

            // The price rows are child rows of the terms: touching the root moves the version, the audit and the events.
            terms.Touch(clock.UtcNow, user.UserId);
        }

        var customerId = command.CustomerId;
        await db.Set<ContractorPrice>().Where(p => p.CustomerId == customerId).ExecuteDeleteAsync(cancellationToken);
        db.Set<ContractorPrice>().AddRange(prices.Select(p => new ContractorPrice(customerId, p.ProductId, p.UnitPrice, clock.UtcNow, user.UserId)));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ContractorReader.LoadAsync(db, customerId, cancellationToken);
    }
}

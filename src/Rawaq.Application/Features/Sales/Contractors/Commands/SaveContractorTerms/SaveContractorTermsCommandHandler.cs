using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Sales.Contractors.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorTerms;

internal sealed class SaveContractorTermsCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock, IUserContext user)
    : ICommandHandler<SaveContractorTermsCommand, Upserted<ContractorTermsResponse>>
{
    public async ValueTask<Result<Upserted<ContractorTermsResponse>>> Handle(SaveContractorTermsCommand command, CancellationToken cancellationToken)
    {
        var draft = new ContractorTermsDraft(command.DiscountPercent ?? 0m, command.DefaultRetentionPercent ?? 0m, command.PaymentTermsDays ?? 0, command.Notes);
        if (ContractorTerms.FailedRules(draft) is { Count: > 0 } failed)
        {
            return ContractorErrors.TermsInvalid(failed);
        }

        if (!await db.Customers.AnyAsync(c => c.Id == command.CustomerId, cancellationToken))
        {
            return CustomerErrors.NotFound;
        }

        await locks.AcquireAsync("contractor:" + command.CustomerId.ToString("N"), cancellationToken);
        var terms = await db.ContractorTerms.FirstOrDefaultAsync(t => t.Id == command.CustomerId, cancellationToken);
        var created = terms is null;
        if (terms is null)
        {
            if (command.ExpectedVersion is not null)
            {
                return Error.StaleVersion;
            }

            var made = ContractorTerms.Create(command.CustomerId, draft);
            if (made.IsFailure)
            {
                return made.Error;
            }

            terms = made.Value;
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

            if (terms.Update(draft, clock.UtcNow, user.UserId) is { IsFailure: true } refused)
            {
                return refused.Error;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new Upserted<ContractorTermsResponse>(
            new ContractorTermsResponse(terms.DiscountPercent, terms.DefaultRetentionPercent, terms.PaymentTermsDays, terms.Notes, terms.Version), created);
    }
}

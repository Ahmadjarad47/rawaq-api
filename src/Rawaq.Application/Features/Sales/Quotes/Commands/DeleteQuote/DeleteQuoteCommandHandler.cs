using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.DeleteQuote;

internal sealed class DeleteQuoteCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteQuoteCommand>
{
    public async ValueTask<Result> Handle(DeleteQuoteCommand command, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == command.Id, cancellationToken);
        if (quote is null)
        {
            return QuoteErrors.NotFound;
        }

        if (!quote.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (quote.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.Quotes.Remove(quote);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

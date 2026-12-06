using Mediator;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Behaviors;

/// <summary>
/// Runs an <see cref="ITransactionalCommand"/> in one transaction: committed when the handler returns a success,
/// rolled back (with its outbox rows and pending cache invalidation) when it returns a failure or throws.
/// </summary>
public sealed class TransactionBehavior<TMessage, TResponse>(IUnitOfWork unitOfWork)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : ITransactionalCommand, IMessage
    where TResponse : Result
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken) =>
        await unitOfWork.InTransactionAsync(async token => await next(message, token), cancellationToken);
}

using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Catalog.Products.Commands.DeleteProduct;

/// <summary>
/// R6, R7: deletes a product nobody uses (every registered <c>IUsageCounter&lt;Product&gt;</c> must say zero); otherwise <c>Product.InUse</c> with the
/// usage per source. Its colours, cost profile and BOM go in the same transaction.
/// </summary>
public sealed record DeleteProductCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;

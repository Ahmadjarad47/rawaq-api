using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Catalog.Media.Commands.DeleteProductMedia;

/// <summary>
/// R7, R11 (spec 28): a soft delete of one live photo or model, with <c>If-Match</c> on the media's own version. Deleting the cover makes the live photo with the lowest sort order
/// the cover in the same transaction. The files stay until the daily sweep (R16); the product row is never changed (section 2.1).
/// </summary>
public sealed record DeleteProductMediaCommand(Guid ProductId, Guid MediaId, uint ExpectedVersion) : ICommand, ITransactionalCommand;

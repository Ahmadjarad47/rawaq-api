using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.ReorderProductMedia;

/// <summary>
/// R8 (spec 28): the new order of a product's media, as the list of <b>every</b> live media id of the product (no missing, extra or repeated id). No <c>If-Match</c>: the full-set check
/// sees any change made since the client read the list, and the last order wins. The product row is never changed (section 2.1).
/// </summary>
public sealed record ReorderProductMediaCommand(Guid ProductId, IReadOnlyList<Guid>? Ids) : ICommand<MediaListResponse>, ITransactionalCommand;

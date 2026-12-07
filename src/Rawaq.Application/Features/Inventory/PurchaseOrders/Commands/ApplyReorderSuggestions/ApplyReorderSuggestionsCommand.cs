using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ApplyReorderSuggestions;

/// <summary>
/// R19: recomputes the suggestions on the server (the client's numbers are not trusted) and creates one draft purchase order per supplier with consecutive numbers, dated today and expected
/// in 7 days. Nothing to suggest is <c>PurchaseOrder.NothingToSuggest</c> (a second apply right after the first finds the quantities already on order). Serialised by a transaction lock.
/// </summary>
public sealed record ApplyReorderSuggestionsCommand(bool IncludeBom) : ICommand<IReadOnlyList<PoResponse>>, ITransactionalCommand;

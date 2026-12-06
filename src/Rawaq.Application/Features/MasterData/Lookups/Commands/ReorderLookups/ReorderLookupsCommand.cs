using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.ReorderLookups;

/// <summary>Sets the display order of one kind to the order of <c>Ids</c> (1, 2, 3...). Ids left out follow, in their current order. Order only, no version needed.</summary>
public sealed record ReorderLookupsCommand(string Kind, IReadOnlyList<Guid> Ids) : ICommand, ITransactionalCommand;

using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.DeleteLookup;

/// <summary>R6, R7: deletes a lookup nobody uses (every registered usage counter must say zero); otherwise <c>Lookup.InUse</c> with the usage per source.</summary>
public sealed record DeleteLookupCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;

using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.UpdateLookup;

/// <summary>R1, R3, R4, R5, R7: edits a lookup. The kind and code in the draft must match the stored ones (or the code is left out).</summary>
public sealed record UpdateLookupCommand(Guid Id, LookupDraft Draft, uint ExpectedVersion) : ICommand<LookupResponse>, ITransactionalCommand;

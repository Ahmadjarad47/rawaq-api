using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.CreateLookup;

/// <summary>R1, R2, R4, R5, R8: adds a lookup. Without a code, one is made from the English then the Arabic name.</summary>
public sealed record CreateLookupCommand(LookupDraft Draft) : ICommand<LookupResponse>, ITransactionalCommand;

using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Commands.DeleteCostProfile;

/// <summary>Deletes the cost profile of a product (needs the version).</summary>
public sealed record DeleteCostProfileCommand(Guid ProductId, uint ExpectedVersion) : ICommand, ITransactionalCommand;

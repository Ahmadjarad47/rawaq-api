using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Catalog.Boms.Commands.DeleteBom;

/// <summary>Deletes the BOM of a product with its lines (needs the version).</summary>
public sealed record DeleteBomCommand(Guid ProductId, uint ExpectedVersion) : ICommand, ITransactionalCommand;

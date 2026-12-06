using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Commands.SaveBom;

/// <summary>
/// R11 to R14: saves the BOM of a product (upsert). No BOM yet: it is created (needs <c>bom.create</c>, no version). One exists: it needs its
/// version (<c>ExpectedVersion</c>, from <c>If-Match</c>) and its lines are replaced as a whole.
/// </summary>
public sealed record SaveBomCommand(Guid ProductId, BomDraft Draft, uint? ExpectedVersion)
    : ICommand<Upserted<BomResponse>>, ITransactionalCommand;

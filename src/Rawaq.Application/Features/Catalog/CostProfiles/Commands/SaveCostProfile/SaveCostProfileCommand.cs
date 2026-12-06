using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Commands.SaveCostProfile;

/// <summary>
/// R9, R10: saves the cost profile of a product (upsert). None yet: it is created (no version needed). One exists: it needs its version
/// (<c>ExpectedVersion</c>, from <c>If-Match</c>).
/// </summary>
public sealed record SaveCostProfileCommand(Guid ProductId, CostProfileDraft Draft, uint? ExpectedVersion)
    : ICommand<Upserted<CostProfileResponse>>, ITransactionalCommand;

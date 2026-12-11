using Rawaq.Domain.Aftersales;

namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a status change: <c>open</c>, <c>done</c>, <c>closed</c> or <c>cancelled</c>, the resolution note and the amount of a paid visit.</summary>
public sealed record ChangeServiceTicketStatusRequest(ServiceTicketStatus? Status, string? ResolutionNote, decimal? ChargeAmount);

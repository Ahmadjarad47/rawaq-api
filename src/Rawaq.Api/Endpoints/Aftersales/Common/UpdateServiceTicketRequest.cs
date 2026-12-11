namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a ticket edit: the contact, the problem, the in-warranty flag, the amount of a paid visit and the internal note.</summary>
public sealed record UpdateServiceTicketRequest(string? ContactName, string? ContactPhone, string? Description, bool? InWarranty, decimal? ChargeAmount, string? StaffNote);

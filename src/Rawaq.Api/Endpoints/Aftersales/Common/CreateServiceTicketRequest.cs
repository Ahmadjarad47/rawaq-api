namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a staff service ticket: the order, optionally one of its doors, the contact (defaults to the customer's) and the problem.</summary>
public sealed record CreateServiceTicketRequest(Guid? OrderId, Guid? DoorUnitId, string? ContactName, string? ContactPhone, string? Description);

namespace Rawaq.Api.Endpoints.Sales.Orders.Common;

/// <summary>The body of the stage change: 0 measure, 1 production, 2 quality, 3 ready, 4 delivered, 5 installed; and whether the customer is told (null follows the settings).</summary>
public sealed record ChangeOrderStageRequest(int? Stage, bool? NotifyCustomer = null);

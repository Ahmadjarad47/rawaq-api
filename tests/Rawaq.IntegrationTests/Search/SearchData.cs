namespace Rawaq.IntegrationTests.Search;

/// <summary>The ids and numbers of the records <see cref="SearchApi.SeedAsync"/> makes.</summary>
public sealed record SearchData(
    Guid CustomerId,
    Guid OrderId,
    string OrderNo,
    Guid QuoteId,
    string QuoteNo,
    Guid ProductId,
    Guid ContactId,
    Guid StockItemId,
    Guid PurchaseOrderId,
    Guid VoucherId,
    Guid SurveyId,
    string SurveyNo,
    Guid ProjectId,
    Guid TicketId,
    string TicketNo,
    Guid DoorUnitId,
    string DoorCode);

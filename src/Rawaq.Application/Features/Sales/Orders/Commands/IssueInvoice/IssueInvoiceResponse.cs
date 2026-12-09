namespace Rawaq.Application.Features.Sales.Orders.Commands.IssueInvoice;

/// <summary>The invoice number and the instant it was issued; <c>Version</c> is the order's new ETag (not part of the JSON body).</summary>
public sealed record IssueInvoiceResponse(string InvoiceNo, DateTimeOffset InvoicedAt, [property: System.Text.Json.Serialization.JsonIgnore] uint Version);

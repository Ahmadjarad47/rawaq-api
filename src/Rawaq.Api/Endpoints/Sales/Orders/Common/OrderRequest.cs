using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Api.Endpoints.Sales.Orders.Common;

/// <summary>
/// The body of create and edit. <c>items[].id</c> is for an existing line of an edit (missing: a new line; a line of the order that is not sent is removed).
/// <c>projectId</c> and <c>phase</c> make the order a phase of a contract project of the same customer (spec 20; no phase without a project). <c>items[].qty</c> is a whole number from 1 to 10000; <c>unitPrice</c> has up to three decimals; <c>color</c> is a colour code of the product.
/// </summary>
public sealed record OrderRequest(Guid CustomerId, string? Site, DateOnly? DueDate, string? Notes, IReadOnlyList<OrderItemInput>? Items, Guid? ProjectId = null, string? Phase = null);

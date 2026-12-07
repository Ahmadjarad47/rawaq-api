namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The key of the transaction lock every command on one order takes (and the stage service), so they run one after the other.</summary>
internal static class OrderLocks
{
    public static string For(Guid orderId) => "order:" + orderId;
}

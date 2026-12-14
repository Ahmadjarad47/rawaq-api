namespace Rawaq.Domain.Sales;

/// <summary>
/// One real stage change of an order (<c>sales.order_stage_events</c>, part 27): from which stage to which, and when. Written on every change, whatever the road (the stage endpoint, production, quality, a job), so the
/// public tracking page can date each step. Never edited; it goes with the order.
/// </summary>
public sealed class OrderStageEvent
{
    public OrderStageEvent(Guid orderId, int fromStage, int toStage, DateTimeOffset at)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
        FromStage = fromStage;
        ToStage = toStage;
        At = at;
    }

    private OrderStageEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public int FromStage { get; private set; }

    public int ToStage { get; private set; }

    public DateTimeOffset At { get; private set; }
}

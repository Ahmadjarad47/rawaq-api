namespace Rawaq.Application.Features.Insights.Delivery.Common;

/// <summary>R13 (the front end <c>deliveryKpis</c>): the jobs of the day, of the week (Sunday to Saturday from <c>WeekStart</c>), every failed one and the open ones (planned or on the way).</summary>
public sealed record DeliveryResponse(int Today, int Week, int Failed, int Open, DateOnly WeekStart);

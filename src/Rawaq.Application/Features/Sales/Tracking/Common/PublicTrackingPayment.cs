namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R8: the payment state (<c>unpaid</c>, <c>partial</c>, <c>paid</c>) and the remaining amount only; no total and no payments.</summary>
public sealed record PublicTrackingPayment(string State, decimal Remaining);

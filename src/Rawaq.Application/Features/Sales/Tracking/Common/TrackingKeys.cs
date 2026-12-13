using System.Globalization;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27: the dedupe keys of the tracking messages, so each one goes out once (R13 to R18).</summary>
internal static class TrackingKeys
{
    public static string Created(Guid orderId) => $"track:{orderId}:created";

    public static string Ready(Guid orderId) => $"track:{orderId}:ready";

    public static string Installed(Guid orderId) => $"track:{orderId}:installed";

    /// <summary>R15: a new day or half-day is a new message; a new team or address alone is not.</summary>
    public static string Visit(Guid orderId, TeamKind kind, DateOnly date, JobWindow window) =>
        string.Create(CultureInfo.InvariantCulture, $"track:{orderId}:{(kind == TeamKind.Delivery ? "delivery" : "installation")}:{date:yyyy-MM-dd}:{(window == JobWindow.Am ? "am" : "pm")}");

    /// <summary>R18: two presses on one day for one link are one message.</summary>
    public static string Manual(Guid orderId, DateOnly today, string token) =>
        string.Create(CultureInfo.InvariantCulture, $"track:{orderId}:link:{today:yyyyMMdd}:{token[..8]}");
}

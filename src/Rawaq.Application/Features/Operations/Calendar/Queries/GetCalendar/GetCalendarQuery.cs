using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Calendar.Common;

namespace Rawaq.Application.Features.Operations.Calendar.Queries.GetCalendar;

/// <summary>
/// The delivery and installation calendar (spec 16 R5 to R10): <c>From</c> and <c>To</c> (both, at most 42 days; none is the current Sunday to Saturday week, <c>Today</c> from the endpoint),
/// <c>TeamId</c>, <c>Kind</c> (<c>delivery</c>, <c>installation</c>, <c>service</c>) and <c>Status</c> (<c>planned</c>, <c>on-the-way</c>, <c>done</c>, <c>failed</c>) narrow the entries; the visits only
/// when <c>VisitsVisible</c> (aftersales.view). Cached 5 minutes; the key carries the period, the filters, the visibility and the day.
/// </summary>
public sealed record GetCalendarQuery(DateOnly? From, DateOnly? To, Guid? TeamId, string? Kind, string? Status, bool VisitsVisible, DateOnly Today) : ICachedQuery<CalendarResponse>
{
    public static readonly IReadOnlyList<string> Kinds = ["delivery", "installation", "service"];

    public static readonly IReadOnlyList<string> Statuses = ["planned", "on-the-way", "done", "failed"];

    public string CacheKey => CacheKeys.For(
        "operations", "calendar", ("from", From), ("to", To), ("team", TeamId), ("kind", Kind), ("status", Status), ("visits", VisitsVisible), ("today", Today));

    public IReadOnlyCollection<string> Tags => ["jobs", "teams", "holidays", "service-tickets", "door-units", "orders", "customers", "settings"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(5);
}

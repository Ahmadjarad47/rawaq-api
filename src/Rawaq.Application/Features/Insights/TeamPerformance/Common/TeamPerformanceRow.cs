using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>
/// One team in the period (spec 24 section 5). <c>OnTimePct</c> and <c>PerWorkDay</c> are null when there is nothing to divide; <c>Tickets</c> is null for a delivery team; <c>Rating</c> is null with no reviews
/// (the screen shows a dash); <c>Commission</c> is null unless the caller may see it (accounting.view).
/// </summary>
public sealed record TeamPerformanceRow(
    Guid TeamId,
    string Name,
    string? NameEn,
    TeamKind Kind,
    bool Active,
    IReadOnlyList<string> Members,
    int JobsDone,
    int OnTime,
    decimal? OnTimePct,
    int Planned,
    int Rescheduled,
    int Failed,
    int FailEvents,
    decimal? PerWorkDay,
    TeamTickets? Tickets,
    TeamRating? Rating,
    decimal? Commission);

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>R11: the sum of a group of teams: the percentage is weighted (on time over done of the whole group) and the rating is weighted by the number of ratings.</summary>
public sealed record TeamPerformanceTotal(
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

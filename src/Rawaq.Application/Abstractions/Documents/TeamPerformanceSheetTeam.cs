using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One team of the team performance workbook (spec 24 section 5). <c>Tickets</c> and <c>InWarrantyTickets</c> are null for a delivery team, <c>Rating</c> without reviews, <c>Commission</c> when the caller may not see it.</summary>
public sealed record TeamPerformanceSheetTeam(
    string Name,
    TeamKind Kind,
    bool Active,
    string Members,
    int JobsDone,
    int OnTime,
    decimal? OnTimePct,
    int Failed,
    int Rescheduled,
    decimal? PerWorkDay,
    int? Tickets,
    int? InWarrantyTickets,
    decimal? Rating,
    decimal? Commission);

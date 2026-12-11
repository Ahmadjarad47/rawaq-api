namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>
/// The retention of a project (spec 20 R10 to R12): the agreed <c>Percent</c> and <c>Months</c>, what is <c>Held</c> now (a percentage of the invoiced total; zero once released),
/// the date it falls due (<c>DueOn</c>, null until the handover) and, when released, the date and the amount.
/// </summary>
public sealed record ProjectRetention(decimal Percent, int Months, decimal Held, DateOnly? DueOn, DateOnly? ReleasedOn, decimal? ReleasedAmount);

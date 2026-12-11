namespace Rawaq.Application.Features.Sales.Statements.Common;

/// <summary>The query of a statement (spec 20 R21): a customer, the period (<c>From</c>..<c>To</c>, inclusive, the last 12 months by default, 5 years at most) and optionally one project.</summary>
public sealed record StatementFilter(Guid CustomerId, DateOnly? From, DateOnly? To, Guid? ProjectId);

using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One stop of the day on the route table: a job (<c>Kind</c> <c>delivery</c> or <c>installation</c>, <c>Reference</c> the order number) or a service visit (<c>service</c>, the ticket number).</summary>
public sealed record DaySheetRow(JobWindow Window, string Kind, string Reference, string CustomerName, string? Phone, string Address, int? Doors, string? Notes);

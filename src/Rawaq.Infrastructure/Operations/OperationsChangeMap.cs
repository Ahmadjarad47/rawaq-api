using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Operations;

/// <summary>
/// Part 08 topics and tags (spec 08 section 2). A station gives <c>stations</c> and <c>stations:{id}</c> plus <c>eta</c> (the capacity of the line) and <c>reports</c>; an inspection gives
/// <c>inspections</c> and <c>reports</c>; a team <c>teams</c>; a job <c>jobs</c> and <c>reports</c>; a public holiday (part 16) <c>holidays</c>. The order that an inspection or a job moves is a tracked <c>Order</c> in the same save, so the order
/// map of part 06 evicts <c>orders</c>, <c>customers</c>, <c>reports</c> and <c>eta</c> with it. The inspection results and the team members are child rows (the team touches its root).
/// </summary>
public sealed class OperationsChangeMap : ChangeMap
{
    public OperationsChangeMap()
    {
        Map<Station>("stations", e => e.Id, _ => ["eta", "reports"]);
        Map<Inspection>("inspections", e => e.Id, _ => ["reports"]);
        Map<Team>("teams", e => e.Id);
        Map<Job>("jobs", e => e.Id, _ => ["reports"]);
        Map<Survey>("surveys", e => e.Id, s => s.CustomerId is { } customer ? ["customers:" + customer] : []);
        Map<Holiday>("holidays", e => e.Id);
    }
}

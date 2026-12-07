using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Crm;

namespace Rawaq.Infrastructure.Crm;

/// <summary>
/// Part 04 topics and tags (spec 04 section 5.1). A customer change also drops <c>reports</c> (customers by type and profit by customer);
/// every activity line drops <c>activities</c> and gives the SSE topic <c>activities</c> (dashboard.view).
/// </summary>
public sealed class CrmChangeMap : ChangeMap
{
    public CrmChangeMap()
    {
        Map<Customer>("customers", e => e.Id, _ => ["reports"]);
        Map<Contact>("contacts", e => e.Id);
        Map<Activity>("activities", e => e.Id);
    }
}

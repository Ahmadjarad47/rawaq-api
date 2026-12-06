using Rawaq.Application.Abstractions.Events;

namespace Rawaq.IntegrationTests.Foundation.Probe;

/// <summary>The ChangeMap a real part would register: topic, record id and extra tags per entity.</summary>
public sealed class ProbeChangeMap : ChangeMap
{
    public ProbeChangeMap()
    {
        Map<ProbeItem>("products", e => e.Id, e => ["probe-reports"]);
        Map<ProbeRestricted>("customers", e => e.Id);
        Map<ProbeOrder>("orders", e => e.Id);
    }
}

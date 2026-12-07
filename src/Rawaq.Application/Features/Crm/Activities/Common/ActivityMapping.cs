using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Common;

internal static class ActivityMapping
{
    public static ActivityItem ToItem(this Activity a) => new(a.Id, a.At, a.Kind, a.Text, a.TextEn, a.Ref, a.Topic, a.EntityId);
}

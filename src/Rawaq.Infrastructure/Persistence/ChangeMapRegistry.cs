using Rawaq.Application.Abstractions.Events;

namespace Rawaq.Infrastructure.Persistence;

/// <summary>
/// The merged ChangeMap of every part. Building it validates the contract: an entity type mapped twice, or a topic that
/// is not in <see cref="TopicPermissions"/>, fails startup.
/// </summary>
public sealed class ChangeMapRegistry
{
    private readonly Dictionary<Type, ChangeRule> _rules = [];

    public ChangeMapRegistry(IEnumerable<IChangeMap> maps)
    {
        foreach (var rule in maps.SelectMany(m => m.Rules))
        {
            if (!TopicPermissions.IsKnown(rule.Topic))
            {
                throw new InvalidOperationException(
                    $"ChangeMap for {rule.EntityType.Name} uses topic '{rule.Topic}' which is not in TopicPermissions.");
            }

            if (!_rules.TryAdd(rule.EntityType, rule))
            {
                throw new InvalidOperationException($"Entity type {rule.EntityType.Name} is mapped by more than one ChangeMap rule.");
            }
        }
    }

    public int Count => _rules.Count;

    public ChangeRule? Find(Type entityType)
    {
        for (var type = entityType; type is not null; type = type.BaseType)
        {
            if (_rules.TryGetValue(type, out var rule))
            {
                return rule;
            }
        }

        return null;
    }
}

namespace Rawaq.Application.Abstractions.Events;

/// <summary>
/// One part's contribution to the single source of cache tags and SSE topics. Register one or more implementations in DI
/// (<c>services.AddSingleton&lt;IChangeMap, MyPartChangeMap&gt;()</c>); they are merged at startup, and an entity type
/// mapped twice (or a topic missing from <see cref="TopicPermissions"/>) fails startup.
/// </summary>
public interface IChangeMap
{
    IReadOnlyCollection<ChangeRule> Rules { get; }
}

/// <summary>Entity type to topic, the id of the topic record the change belongs to, and the extra tags it invalidates.</summary>
public sealed record ChangeRule(
    Type EntityType,
    string Topic,
    Func<object, Guid> IdOf,
    Func<object, IEnumerable<string>> ExtraTags);

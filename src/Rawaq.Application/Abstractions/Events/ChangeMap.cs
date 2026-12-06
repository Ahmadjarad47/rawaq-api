namespace Rawaq.Application.Abstractions.Events;

/// <summary>
/// Base class for a part's change map. Every rule always invalidates <c>topic</c> and <c>topic:id</c>;
/// <c>extraTags</c> adds the derived ones (for example <c>customers:{customerId}</c>, <c>reports</c>, <c>eta</c>).
/// For a child entity <c>idOf</c> returns the parent's id (<c>OrderPayment</c> to <c>orders:{orderId}</c>).
/// </summary>
public abstract class ChangeMap : IChangeMap
{
    private readonly List<ChangeRule> _rules = [];

    public IReadOnlyCollection<ChangeRule> Rules => _rules;

    protected void Map<TEntity>(string topic, Func<TEntity, Guid> idOf, Func<TEntity, IEnumerable<string>>? extraTags = null)
        where TEntity : class =>
        _rules.Add(new ChangeRule(
            typeof(TEntity),
            topic,
            entity => idOf((TEntity)entity),
            entity => extraTags is null ? [] : extraTags((TEntity)entity)));
}

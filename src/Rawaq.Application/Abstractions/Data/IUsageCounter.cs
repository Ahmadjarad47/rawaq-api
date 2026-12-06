namespace Rawaq.Application.Abstractions.Data;

/// <summary>
/// The one mechanism for protected deletes (spec 00 section 6). Every place that points at a <typeparamref name="TTarget"/> registers a counter
/// with a <see cref="Source"/> name; a delete command adds up all of them and refuses with <c>&lt;X&gt;.InUse</c> (409) and the per-source numbers
/// when the total is above zero. One query per counter, on an indexed column. The foreign key (RESTRICT) covers the race.
/// </summary>
/// <typeparam name="TTarget">What is being deleted (the entity itself, or a <c>LookupRef</c> for a lookup).</typeparam>
public interface IUsageCounter<in TTarget>
{
    /// <summary>The name shown in the <c>usage</c> list (for example <c>check-items</c>, <c>products</c>).</summary>
    string Source { get; }

    Task<int> CountAsync(TTarget target, CancellationToken cancellationToken);
}

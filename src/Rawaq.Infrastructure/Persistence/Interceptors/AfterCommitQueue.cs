namespace Rawaq.Infrastructure.Persistence.Interceptors;

/// <summary>The side effects of a running transaction, held until it commits.</summary>
public sealed class AfterCommitQueue
{
    private readonly List<Func<Task>> _pending = [];

    public void Add(Func<Task> work) => _pending.Add(work);

    /// <summary>Hands over what was queued and forgets it.</summary>
    public IReadOnlyList<Func<Task>> Take()
    {
        var pending = _pending.ToList();
        _pending.Clear();
        return pending;
    }
}

namespace Rawaq.Application.Abstractions.Caching;

/// <summary>
/// Side effects that must only happen after the current transaction commits (dropped on rollback).
/// Writes outside the change tracker (<c>ExecuteUpdate</c>, COPY) must call <see cref="InvalidateTags"/> explicitly.
/// </summary>
public interface IAfterCommit
{
    void InvalidateTags(params string[] tags);

    void Run(Func<Task> work);
}

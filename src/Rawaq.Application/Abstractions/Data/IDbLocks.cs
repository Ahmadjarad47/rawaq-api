namespace Rawaq.Application.Abstractions.Data;

/// <summary>Transaction-scoped database locks (<c>pg_advisory_xact_lock(hashtext(key))</c>). Needs an open transaction.</summary>
public interface IDbLocks
{
    Task AcquireAsync(string key, CancellationToken cancellationToken = default);
}

namespace Rawaq.Application.Abstractions.Data;

/// <summary>
/// Gap-free human numbers (<c>numbering.counters</c>). Must run inside the creating transaction
/// (a rollback gives the number back); outside one it throws (R13, a developer error).
/// </summary>
public interface INumberAllocator
{
    /// <param name="scope">For example <c>quote</c>, <c>order</c>.</param>
    /// <param name="year">0 for a sequence that never resets; the year for a yearly one.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task<long> NextAsync(string scope, short year = 0, CancellationToken cancellationToken = default);
}

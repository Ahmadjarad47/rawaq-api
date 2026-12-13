using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Operations;

/// <summary>
/// A condition a job must meet before it is done (added by part 15 to part 08; multiple registrations). <c>ChangeJobStatus</c> asks every registered check, in the same transaction,
/// before the job becomes <c>done</c>; the first failure stops it. Part 15 registers the customer signature check (spec 15 R14).
/// </summary>
public interface IJobCompletionCheck
{
    Task<Result> CheckAsync(Job job, CancellationToken cancellationToken);
}

using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Jobs.Common;

/// <summary>
/// The body of a create (<c>orderId</c> and <c>kind</c> are used) and an edit (they are ignored: the order and the kind stay) of a job: the team, the day (not Friday or Saturday), the window (<c>am</c> or <c>pm</c>), the
/// address (the order site by default on a create) and notes.
/// </summary>
public sealed record JobRequest(Guid? OrderId, Guid? TeamId, TeamKind? Kind, DateOnly? Date, JobWindow? Window, string? Address, string? Notes);

using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.CreateProject;

/// <summary>
/// Spec 20 R1 to R3: a new contract project for an active customer, <c>active</c>, numbered <c>PRJ-YYYY-NNN</c> from the yearly counter, with the <c>project</c> activity line,
/// in one transaction. No <c>RetentionPercent</c> takes the customer's default from the contractor terms (R3), no <c>RetentionMonths</c> takes 12.
/// </summary>
public sealed record CreateProjectCommand(
    Guid CustomerId, string? Name, string? Site, decimal? RetentionPercent, int? RetentionMonths, DateOnly? ExpectedHandover, string? Notes)
    : ICommand<ProjectResponse>, ITransactionalCommand;

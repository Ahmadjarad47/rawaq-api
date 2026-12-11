using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.UpdateProject;

/// <summary>
/// Spec 20 R1, R7, R8: edits a project (If-Match). The customer may not change when the project has orders, and the retention percent may not change once the retention
/// is released. A missing retention percent or months keeps the current value.
/// </summary>
public sealed record UpdateProjectCommand(
    Guid Id, Guid CustomerId, string? Name, string? Site, decimal? RetentionPercent, int? RetentionMonths, DateOnly? ExpectedHandover, string? Notes, uint ExpectedVersion)
    : ICommand<ProjectResponse>, ITransactionalCommand;

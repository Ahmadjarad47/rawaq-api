using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.HandoverProject;

/// <summary>Spec 20 R9: hands the project over on a date that is not after today (Kuwait), from <c>active</c> only (If-Match). Fixes <c>handedOverOn</c>, so the retention falls due 12 months later (R11).</summary>
public sealed record HandoverProjectCommand(Guid Id, DateOnly? On, uint ExpectedVersion) : ICommand<ProjectResponse>, ITransactionalCommand;

using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.ReopenProject;

/// <summary>Spec 20 R14: a closed project goes back to <c>handed-over</c> (If-Match), nothing else changes.</summary>
public sealed record ReopenProjectCommand(Guid Id, uint ExpectedVersion) : ICommand<ProjectResponse>, ITransactionalCommand;

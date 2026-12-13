using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Projects.Commands.DeleteProject;

/// <summary>Spec 20 R15: deletes a project with no orders (If-Match); otherwise <c>Project.InUse</c> (409) with the usage per source.</summary>
public sealed record DeleteProjectCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;

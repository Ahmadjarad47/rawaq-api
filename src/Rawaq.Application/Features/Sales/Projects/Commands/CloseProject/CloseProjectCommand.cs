using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Commands.CloseProject;

/// <summary>Spec 20 R13: closes a handed over project (If-Match) once its retention is released (or none is due), every order is completed or cancelled and nothing is due. Otherwise 409 <c>Project.CannotClose</c> with <c>reasons</c>.</summary>
public sealed record CloseProjectCommand(Guid Id, uint ExpectedVersion) : ICommand<ProjectResponse>, ITransactionalCommand;

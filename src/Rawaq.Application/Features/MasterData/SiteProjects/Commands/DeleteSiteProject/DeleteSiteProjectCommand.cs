using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.DeleteSiteProject;

/// <summary>R12: deletes a public-site project (nothing points at one).</summary>
public sealed record DeleteSiteProjectCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;

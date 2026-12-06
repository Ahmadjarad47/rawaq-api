using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.UpdateSiteProject;

/// <summary>R11: edits a public-site project; only a changed sector, family or colour has to be active.</summary>
public sealed record UpdateSiteProjectCommand(Guid Id, SiteProjectDraft Draft, uint ExpectedVersion)
    : ICommand<SiteProjectResponse>, ITransactionalCommand;

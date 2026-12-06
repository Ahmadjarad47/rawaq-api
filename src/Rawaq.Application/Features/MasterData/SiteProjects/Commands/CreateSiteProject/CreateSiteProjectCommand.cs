using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.CreateSiteProject;

/// <summary>R11: adds a public-site project; its sector, family and colour must exist and be active.</summary>
public sealed record CreateSiteProjectCommand(SiteProjectDraft Draft) : ICommand<SiteProjectResponse>, ITransactionalCommand;

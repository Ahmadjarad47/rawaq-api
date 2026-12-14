using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.UpdateTechSurvey;

/// <summary>
/// Spec 17 R12, R6: replaces a draft survey of the technician (their team's or their own) through the replace of part 21 with If-Match. A new team must be one of theirs (<c>Tech.TeamNotYours</c>);
/// a replayed <c>Key</c> answers the survey as it is.
/// </summary>
public sealed record UpdateTechSurveyCommand(
    Guid Id,
    Guid? ClientId,
    Guid? CustomerId,
    Guid? QuoteId,
    string? ContactName,
    string? Phone,
    string? Address,
    string? City,
    DateOnly? VisitDate,
    Guid? TeamId,
    string? Surveyor,
    string? Notes,
    IReadOnlyList<SurveyOpeningInput>? Openings,
    uint ExpectedVersion,
    Guid? Key) : ICommand<TechWrite<SurveyResponse>>, ITransactionalCommand;

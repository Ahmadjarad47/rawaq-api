using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.CreateTechSurvey;

/// <summary>
/// Spec 17 R11: a survey made in the technician app, through the create of part 21 (idempotent by <c>ClientId</c>, its R1 to R6). The team must be one of the technician's
/// (<c>Tech.TeamNotYours</c>); without one it is their first team, and an empty surveyor is the user's name.
/// </summary>
public sealed record CreateTechSurveyCommand(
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
    IReadOnlyList<SurveyOpeningInput>? Openings) : ICommand<CreatedSurvey>;

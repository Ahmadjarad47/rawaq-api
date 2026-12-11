using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.UpdateSurvey;

/// <summary>
/// R7: replaces the header and the openings of a draft survey (If-Match; <c>Survey.NotEditable</c> otherwise). An opening whose <c>ClientId</c> matches an existing one is updated, the missing ones are
/// removed and the new ones added. The same checks as a create (R1 to R6); <c>ClientId</c> of the survey is ignored (it never changes).
/// </summary>
public sealed record UpdateSurveyCommand(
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
    uint ExpectedVersion) : ICommand<SurveyResponse>, ISurveyInput;

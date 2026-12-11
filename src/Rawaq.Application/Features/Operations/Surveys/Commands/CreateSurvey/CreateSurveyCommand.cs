using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.CreateSurvey;

/// <summary>
/// R1 to R6: a new survey (status <c>draft</c>) numbered <c>SRV-YYYY-NNNNN</c> from the yearly counter, with its openings. A missing name, phone or city is filled from the customer or the quote (R2); the customer
/// and team must exist and be active (R2, R3); products, colours and accessories are checked (R6). Idempotent (R4): a <c>ClientId</c> that already made a survey of the same user returns that survey (not a copy),
/// of another user is <c>Survey.ClientIdTaken</c>.
/// </summary>
public sealed record CreateSurveyCommand(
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
    IReadOnlyList<SurveyOpeningInput>? Openings) : ICommand<CreatedSurvey>, ITransactionalCommand, ISurveyInput;

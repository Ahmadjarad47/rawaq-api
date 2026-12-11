using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>One survey with its openings and the quotes it became, and its version (the ETag).</summary>
public sealed record SurveyResponse(
    Guid Id,
    Guid? ClientId,
    string No,
    Guid? CustomerId,
    Guid? QuoteId,
    string? QuoteNo,
    string ContactName,
    string Phone,
    string Address,
    string? City,
    DateOnly VisitDate,
    Guid? TeamId,
    string? TeamName,
    string? Surveyor,
    SurveyStatus Status,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ConvertedAt,
    DateTimeOffset? CancelledAt,
    string? Notes,
    int OpeningsCount,
    int DoorCount,
    IReadOnlyList<SurveyOpeningResponse> Openings,
    IReadOnlyList<SurveyQuoteRef> Quotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    uint Version);

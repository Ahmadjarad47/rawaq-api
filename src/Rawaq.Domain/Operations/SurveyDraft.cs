namespace Rawaq.Domain.Operations;

/// <summary>
/// The header of a survey as the handler hands it to the domain: the name, phone and city are already filled from the customer or the quote (R2). The customer, quote and team
/// ids are checked against the database by the handler.
/// </summary>
public sealed record SurveyDraft(
    Guid? ClientId,
    Guid? CustomerId,
    Guid? QuoteId,
    string? ContactName,
    string? Phone,
    string? Address,
    string? City,
    DateOnly VisitDate,
    Guid? TeamId,
    string? Surveyor,
    string? Notes);

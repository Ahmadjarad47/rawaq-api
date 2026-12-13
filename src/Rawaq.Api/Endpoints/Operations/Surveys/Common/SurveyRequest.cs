using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Api.Endpoints.Operations.Surveys.Common;

/// <summary>
/// The body of a survey create and replace (spec 21 section 5). <c>clientId</c> is the id the device gave the survey (a create with a known one returns the same survey, 200); it is ignored on a replace.
/// A missing <c>contactName</c>, <c>phone</c> or <c>city</c> is filled from the customer or the quote. An opening has <c>label</c>, <c>width</c>, <c>height</c>, <c>wallDepth</c>, <c>direction</c> (<c>left-in</c>,
/// <c>right-in</c>, <c>left-out</c>, <c>right-out</c>, <c>double</c>, <c>sliding</c>), <c>productId</c>, <c>color</c>, <c>accessoryCodes</c> (missing = the defaults, [] = none), <c>qty</c>, <c>notes</c> and its own
/// <c>clientId</c> (a replace matches an existing opening by it).
/// </summary>
public sealed record SurveyRequest(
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
    IReadOnlyList<SurveyOpeningInput>? Openings);

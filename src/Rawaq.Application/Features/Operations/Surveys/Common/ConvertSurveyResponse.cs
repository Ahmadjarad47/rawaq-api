namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>The survey after the conversion (status <c>converted</c>) and the quotes it made, with the ETag of the survey.</summary>
public sealed record ConvertSurveyResponse(SurveyResponse Survey, IReadOnlyList<ConvertedQuote> Quotes);

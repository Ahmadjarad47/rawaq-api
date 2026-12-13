namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>The outcome of a create: the survey, and whether it is new (201) or the one a retry with the same client id already made (200, R4).</summary>
public sealed record CreatedSurvey(SurveyResponse Survey, bool IsNew);

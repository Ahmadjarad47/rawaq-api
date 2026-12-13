namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>The tab counters of the surveys screen; <c>today</c> is the visits planned for today (not counting cancelled ones).</summary>
public sealed record SurveyCountsResponse(int All, int Draft, int Submitted, int Converted, int Cancelled, int Today);

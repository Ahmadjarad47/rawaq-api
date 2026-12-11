using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyCounts;

/// <summary>The tab counters of the surveys screen: all, per status, and the visits of today (not counting cancelled ones).</summary>
public sealed record GetSurveyCountsQuery : IQuery<SurveyCountsResponse>;

using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary><c>GET /tech/surveys</c> (spec 17 R10): the technician's surveys, newest visit first, up to 100.</summary>
public sealed record TechSurveysResponse(IReadOnlyList<SurveyListItem> Items);

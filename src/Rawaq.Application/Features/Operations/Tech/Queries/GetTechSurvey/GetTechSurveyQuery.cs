using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurvey;

/// <summary>Spec 17 R1: a survey of the technician's teams or made by them, as part 21 shows it; any other is <c>Survey.NotFound</c> (404).</summary>
public sealed record GetTechSurveyQuery(Guid Id) : IQuery<SurveyResponse>;

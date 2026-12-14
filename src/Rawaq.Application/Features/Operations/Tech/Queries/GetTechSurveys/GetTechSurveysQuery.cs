using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurveys;

/// <summary>
/// Spec 17 R10: the surveys of the technician's teams or made by the technician, not cancelled, drafts of any date and the others with a visit from sixty days back on; newest visit first, up to 100.
/// </summary>
public sealed record GetTechSurveysQuery : IQuery<TechSurveysResponse>;

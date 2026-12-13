using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;

/// <summary>One survey with its openings (the out-of-range flag of each) and the quotes it became, and its version (the ETag). Not cached: the flag depends on the settings and the names on the catalog.</summary>
public sealed record GetSurveyByIdQuery(Guid Id) : IQuery<SurveyResponse>;

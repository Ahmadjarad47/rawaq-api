using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Operations.Surveys.Common;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveys;

/// <summary>A page of surveys (spec 21 section 5): filtered by status, team, customer, visit dates and a free text (number, name, phone, address), sorted by the visit or the creation.</summary>
public sealed record GetSurveysQuery(SurveyFilter Filter, int Page, int PageSize) : IQuery<PagedList<SurveyListItem>>;

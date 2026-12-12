using FluentValidation;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamPerformance;

internal sealed class GetTeamPerformanceQueryValidator : AbstractValidator<GetTeamPerformanceQuery>
{
    public GetTeamPerformanceQueryValidator() =>
        RuleFor(q => q.Kind).Must(TeamPerformanceKinds.IsKind).WithMessage("النوع: delivery أو installation.").OverridePropertyName("kind");
}

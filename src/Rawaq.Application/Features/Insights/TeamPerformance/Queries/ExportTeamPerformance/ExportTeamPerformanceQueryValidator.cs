using FluentValidation;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.ExportTeamPerformance;

internal sealed class ExportTeamPerformanceQueryValidator : AbstractValidator<ExportTeamPerformanceQuery>
{
    public ExportTeamPerformanceQueryValidator() =>
        RuleFor(q => q.Kind).Must(TeamPerformanceKinds.IsKind).WithMessage("النوع: delivery أو installation.").OverridePropertyName("kind");
}

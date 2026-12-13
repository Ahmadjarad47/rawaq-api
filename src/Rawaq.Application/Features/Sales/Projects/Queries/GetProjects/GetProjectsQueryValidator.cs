using FluentValidation;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Queries.GetProjects;

internal sealed class GetProjectsQueryValidator : AbstractValidator<GetProjectsQuery>
{
    public GetProjectsQueryValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || ProjectFilter.Statuses.Contains(v)).WithMessage("الحالة: all أو active أو handed-over أو closed.")
            .OverridePropertyName("status");
        RuleFor(q => q.Filter.Sort)
            .Must(v => string.IsNullOrEmpty(v) || ProjectFilter.SortFields.Contains(v)).WithMessage("الفرز: newest أو name أو due.")
            .OverridePropertyName("sort");
    }
}

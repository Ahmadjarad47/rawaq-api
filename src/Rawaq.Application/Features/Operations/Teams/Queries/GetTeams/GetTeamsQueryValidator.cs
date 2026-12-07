using FluentValidation;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetTeams;

internal sealed class GetTeamsQueryValidator : AbstractValidator<GetTeamsQuery>
{
    public GetTeamsQueryValidator() =>
        RuleFor(q => q.Kind)
            .Must(v => string.IsNullOrEmpty(v) || GetTeamsQuery.Kinds.Contains(v)).WithMessage("النوع: delivery أو installation.")
            .OverridePropertyName("kind");
}

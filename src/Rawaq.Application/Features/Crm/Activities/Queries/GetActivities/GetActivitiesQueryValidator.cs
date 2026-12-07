using FluentValidation;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Queries.GetActivities;

internal sealed class GetActivitiesQueryValidator : AbstractValidator<GetActivitiesQuery>
{
    public GetActivitiesQueryValidator() =>
        RuleFor(q => q.Kind)
            .Must(kind => string.IsNullOrEmpty(kind) || Enum.TryParse<ActivityKind>(kind, ignoreCase: true, out _))
            .WithMessage("نوع النشاط غير معروف: order أو stage أو payment أو quote أو customer أو stock أو production أو quality أو delivery.");
}

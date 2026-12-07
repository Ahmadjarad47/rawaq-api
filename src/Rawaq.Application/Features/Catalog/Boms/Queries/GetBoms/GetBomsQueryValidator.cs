using FluentValidation;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;

internal sealed class GetBomsQueryValidator : AbstractValidator<GetBomsQuery>
{
    public GetBomsQueryValidator() =>
        RuleFor(q => q.Include)
            .Must(v => string.IsNullOrEmpty(v) || v == GetBomsQuery.LinesInclude).WithMessage("include: lines فقط.")
            .OverridePropertyName("include");
}

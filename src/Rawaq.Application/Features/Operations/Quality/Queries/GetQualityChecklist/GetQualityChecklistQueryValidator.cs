using FluentValidation;

namespace Rawaq.Application.Features.Operations.Quality.Queries.GetQualityChecklist;

internal sealed class GetQualityChecklistQueryValidator : AbstractValidator<GetQualityChecklistQuery>
{
    public GetQualityChecklistQueryValidator() =>
        RuleFor(q => q.OrderId).Must(v => v is { } id && id != Guid.Empty).WithMessage("الطلب مطلوب.").OverridePropertyName("orderId");
}

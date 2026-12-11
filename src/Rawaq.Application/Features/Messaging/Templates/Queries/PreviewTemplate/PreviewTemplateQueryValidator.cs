using FluentValidation;

namespace Rawaq.Application.Features.Messaging.Templates.Queries.PreviewTemplate;

internal sealed class PreviewTemplateQueryValidator : AbstractValidator<PreviewTemplateQuery>
{
    public PreviewTemplateQueryValidator() =>
        RuleFor(q => q.Lang).Must(v => v is "ar" or "en").WithMessage("اللغة: ar أو en.").OverridePropertyName("lang");
}

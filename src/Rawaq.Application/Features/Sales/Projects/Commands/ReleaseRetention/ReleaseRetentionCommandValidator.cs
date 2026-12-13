using FluentValidation;

namespace Rawaq.Application.Features.Sales.Projects.Commands.ReleaseRetention;

internal sealed class ReleaseRetentionCommandValidator : AbstractValidator<ReleaseRetentionCommand>
{
    public ReleaseRetentionCommandValidator() => RuleFor(c => c.On).NotNull().WithMessage("تاريخ فك المحتجزات مطلوب.");
}

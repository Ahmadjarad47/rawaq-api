using FluentValidation;

namespace Rawaq.Application.Features.Operations.Inspections.Commands.RecordInspection;

/// <summary>Only the shape the domain cannot name: the order is required. The other rules keep their own error codes (<c>Inspection.NoResults</c>, <c>Inspection.InspectorInvalid</c>...).</summary>
internal sealed class RecordInspectionCommandValidator : AbstractValidator<RecordInspectionCommand>
{
    public RecordInspectionCommandValidator() =>
        RuleFor(c => c.OrderId).Must(v => v is { } id && id != Guid.Empty).WithMessage("الطلب مطلوب.");
}

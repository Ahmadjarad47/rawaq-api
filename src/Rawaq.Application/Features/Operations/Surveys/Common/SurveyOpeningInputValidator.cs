using FluentValidation;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>R5: the shape of one opening, one Arabic message per field (the keys come out as <c>openings[3].width</c>). The size limits of the settings are checked at the submit (R8), not here.</summary>
internal sealed class SurveyOpeningInputValidator : AbstractValidator<SurveyOpeningInput>
{
    public SurveyOpeningInputValidator()
    {
        RuleFor(o => o.Label).Must(v => v?.Trim().Length is > 0 and <= SurveyOpening.LabelMaxLength).WithMessage("الغرفة أو الموقع مطلوب (حتى 60 حرفاً).");
        RuleFor(o => o.Width).InclusiveBetween(SurveyOpening.MinSize, SurveyOpening.MaxSize).WithMessage("العرض من 30 إلى 1000 سم.");
        RuleFor(o => o.Height).InclusiveBetween(SurveyOpening.MinSize, SurveyOpening.MaxSize).WithMessage("الارتفاع من 30 إلى 1000 سم.");
        RuleFor(o => o.WallDepth).Must(v => v is null || v is >= SurveyOpening.MinWallDepth and <= SurveyOpening.MaxWallDepth).WithMessage("سماكة الحيط من 5 إلى 80 سم.");
        RuleFor(o => o.Direction).Must(v => v is { } d && Enum.IsDefined(d)).WithMessage("اتجاه الفتح: left-in أو right-in أو left-out أو right-out أو double أو sliding.");
        RuleFor(o => o.Qty).InclusiveBetween(SurveyOpening.MinQty, SurveyOpening.MaxQty).WithMessage("الكمية من 1 إلى 50.");
        RuleFor(o => o.Notes).Must(v => (v?.Trim().Length ?? 0) <= SurveyOpening.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 200 حرف.");
        RuleFor(o => o.Color).Must(v => (v?.Trim().Length ?? 0) <= SurveyOpening.ColorMaxLength).WithMessage("رمز اللون طويل.");
        RuleFor(o => o.AccessoryCodes)
            .Must(v => v is null || v.All(c => !string.IsNullOrWhiteSpace(c) && c.Trim().Length <= SurveyOpening.ColorMaxLength))
            .WithMessage("رمز إكسسوار غير صحيح.");
    }
}

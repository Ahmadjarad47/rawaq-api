using FluentValidation;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.CreatePublicQuote;

/// <summary>
/// Input rules of the public request (R1, R5, R6, R11), one Arabic message per field; the size limits come from the settings (cached master data)
/// and the message names the limit.
/// </summary>
internal sealed class CreatePublicQuoteCommandValidator : AbstractValidator<CreatePublicQuoteCommand>
{
    private const int MaxEtaDays = 365;

    public CreatePublicQuoteCommandValidator(IMasterDataReader master, IClock clock)
    {
        RuleFor(c => c.CustomerName)
            .Must(v => v?.Trim().Length is > 0 and <= Quote.NameMaxLength).WithMessage("الاسم مطلوب (حتى 120 حرفاً).");
        RuleFor(c => c.Phone)
            .Must(v => CrmRules.IsPhone(v, Quote.MinPhoneDigits)).WithMessage("رقم الهاتف مطلوب ويحتوي على 8 أرقام على الأقل (حتى 30 حرفاً).");
        RuleFor(c => c.Email)
            .Must(v => string.IsNullOrWhiteSpace(v) || CrmRules.IsEmail(v)).WithMessage("صيغة البريد الإلكتروني غير صحيحة.");
        RuleFor(c => c.City)
            .Must(v => (v?.Trim().Length ?? 0) <= Quote.CityMaxLength).WithMessage("المدينة يجب ألا تتجاوز 80 حرفاً.");
        RuleFor(c => c.Notes)
            .Must(v => (v?.Trim().Length ?? 0) <= CrmRules.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 2000 حرف.");
        RuleFor(c => c.Source)
            .Must(v => v is "configurator" or "contact").WithMessage("المصدر: configurator أو contact.");
        RuleFor(c => c.Eta)
            .Must(v => v is null || (v >= clock.Today && v <= clock.Today.AddDays(MaxEtaDays)))
            .WithMessage("تاريخ التسليم المتوقع بين اليوم والسنة القادمة.");

        RuleForEach(c => c.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId).NotEmpty().WithMessage("المنتج مطلوب.");
            line.RuleFor(l => l.Color).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("اللون مطلوب.");
            line.RuleFor(l => l.Qty).InclusiveBetween(Quote.MinQty, Quote.MaxQty).WithMessage("الكمية من 1 إلى 500.");
            line.RuleFor(l => l.Width).CustomAsync(async (width, context, token) =>
            {
                var sizes = (await master.GetSettingsAsync(token)).Sizes;
                if (width < sizes.MinW || width > sizes.MaxW)
                {
                    context.AddFailure($"العرض بين {sizes.MinW} و{sizes.MaxW} سم.");
                }
            });
            line.RuleFor(l => l.Height).CustomAsync(async (height, context, token) =>
            {
                var sizes = (await master.GetSettingsAsync(token)).Sizes;
                if (height < sizes.MinH || height > sizes.MaxH)
                {
                    context.AddFailure($"الارتفاع بين {sizes.MinH} و{sizes.MaxH} سم.");
                }
            });
        });
    }
}

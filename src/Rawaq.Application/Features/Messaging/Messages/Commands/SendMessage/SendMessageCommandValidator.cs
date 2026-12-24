using FluentValidation;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.SendMessage;

internal sealed class SendMessageCommandValidator : AbstractValidator<SendMessageCommand>
{
    private static readonly string[] SubjectTypes = ["quote", "order", "service_ticket", "customer"];

    public SendMessageCommandValidator()
    {
        RuleFor(c => c.TemplateCode).NotEmpty().MaximumLength(41);
        RuleFor(c => c.Lang).Must(v => v is null or "ar" or "en").WithMessage("اللغة: ar أو en.");
        RuleFor(c => c.Channel).Must(v => string.IsNullOrEmpty(v) || v == "email").WithMessage("القناة المطلوبة: email فقط.");
        RuleFor(c => c.SubjectType).Must(v => string.IsNullOrEmpty(v) || SubjectTypes.Contains(v)).WithMessage("نوع الموضوع غير معروف.");
        RuleFor(c => c.ToName).MaximumLength(150);
        RuleFor(c => c.ToPhone).MaximumLength(30);
        RuleFor(c => c.ToEmail).MaximumLength(254);
        RuleFor(c => c.EmailSubject).Must(v => v is null || (v.Length <= MessageTemplate.SubjectMaxLength && !v.Any(char.IsControl))).WithMessage("عنوان الإيميل سطر واحد حتى 120 حرفاً.");
    }
}

using FluentValidation;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Queries.GetMessages;

internal sealed class GetMessagesQueryValidator : AbstractValidator<GetMessagesQuery>
{
    public GetMessagesQueryValidator()
    {
        RuleFor(q => q.Status).Must(v => string.IsNullOrEmpty(v) || Enum.TryParse<MessageStatus>(v, true, out _)).WithMessage("الحالة: queued أو sent أو failed أو cancelled.").OverridePropertyName("status");
        RuleFor(q => q.Channel).Must(v => string.IsNullOrEmpty(v) || Enum.TryParse<MessageChannel>(v, true, out _)).WithMessage("القناة: manual أو whatsapp أو email.").OverridePropertyName("channel");
    }
}

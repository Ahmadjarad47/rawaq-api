using FluentValidation;
using Rawaq.Domain.Assistant;

namespace Rawaq.Application.Features.Assistant.Questions.Commands.AskQuestion;

/// <summary>R3.</summary>
internal sealed class AskQuestionCommandValidator : AbstractValidator<AskQuestionCommand>
{
    public AskQuestionCommandValidator() =>
        RuleFor(c => c.Text)
            .Must(t => t?.Trim().Length is > 0 and <= ConversationMessage.QuestionMaxLength)
            .WithMessage("اكتب سؤالك (حتى 2000 حرف).")
            .OverridePropertyName("text");
}

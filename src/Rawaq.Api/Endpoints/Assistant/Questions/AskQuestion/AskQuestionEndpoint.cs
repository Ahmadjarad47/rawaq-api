using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Questions.Commands.AskQuestion;
using Rawaq.Application.Features.Assistant.Questions.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Questions.AskQuestion;

internal sealed class AskQuestionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("assistant/conversations/{id:guid}/messages", async (Guid id, AskQuestionRequest r, ISender sender, IAssistantTurnRunner runner, HttpContext http) =>
            {
                var accepted = await sender.Send(new AskQuestionCommand(id, r.Text), http.RequestAborted);
                return accepted.IsFailure ? accepted.Error.ToProblem() : new AssistantStreamResult(runner.RunAsync(accepted.Value, http.RequestAborted));
            })
            .RequireAuthorization(Permissions.AssistantView)
            .RequireRateLimiting(RateLimitPolicies.Assistant)
            .WithTags(AssistantTags.Chat)
            .WithSummary("سؤال للمساعد (assistant.view): الجواب بث text/event-stream")
            .WithDescription(
                "الجسم { text } (1..2000 حرف). أحداث البث: start {conversationId, userMessageId, assistantMessageId}، tool {callId, name, label, status: running|done|error|denied, ms}، " +
                "delta {text}، done {assistantMessageId, status, stopReason, usage}، error {code, title, detail}؛ و«: ping» كل 15 ث. قبل البث أخطاء problem+json: " +
                "400 تحقق، 404 Assistant.ConversationNotFound، 409 Assistant.Busy / Assistant.ConversationFull، 429 RateLimit.Exceeded / Assistant.DailyLimit، 503 Assistant.Disabled (لا مفتاح).");
}

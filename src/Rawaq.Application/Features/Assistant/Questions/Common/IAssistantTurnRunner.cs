namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>
/// Answers an accepted question (spec 11 sections 4 and 6): the model loop with the tools, streamed as events, then the answer stored, the lock released and the
/// audit row written — also when the model fails (R11) or the client leaves (R13). Always ends with <see cref="DoneEvent"/> or <see cref="ErrorEvent"/>.
/// </summary>
public interface IAssistantTurnRunner
{
    IAsyncEnumerable<StreamEvent> RunAsync(QuestionTurn turn, CancellationToken cancellationToken);
}

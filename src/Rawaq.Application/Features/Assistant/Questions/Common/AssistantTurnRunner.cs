using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>
/// The model loop (manual tool loop, spec 11 section 6). It runs as a producer writing to a channel, so the answer is stored even when the client leaves mid stream
/// (R13): the stream reader only forwards. Tool calls of one turn run in parallel, each in its own DI scope; storing the answer uses a scope of its own too.
/// </summary>
internal sealed partial class AssistantTurnRunner(
    IAssistantModel model,
    ToolCatalog catalog,
    AssistantSettings settings,
    IServiceScopeFactory scopes,
    IClock clock,
    ILogger<AssistantTurnRunner> logger) : IAssistantTurnRunner
{
    public async IAsyncEnumerable<StreamEvent> RunAsync(QuestionTurn turn, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<StreamEvent>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        var producer = Task.Run(() => ProduceAsync(turn, channel.Writer, cancellationToken), CancellationToken.None);
        try
        {
            // Not the request token: the producer always completes the channel, after storing the answer.
            await foreach (var item in channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                yield return item;
            }
        }
        finally
        {
            await producer;
        }
    }

    private async Task ProduceAsync(QuestionTurn turn, ChannelWriter<StreamEvent> events, CancellationToken cancellationToken)
    {
        var answer = new AnswerBuilder(model.ModelName);
        StreamEvent? last = null;
        await events.WriteAsync(new StartEvent(turn.ConversationId, turn.UserMessageId, turn.AssistantMessageId), CancellationToken.None);

        // R4: an answer never outlives its lock (the stale-lock window is longer than this ceiling).
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(settings.MaxTurn);
        try
        {
            last = await LoopAsync(turn, answer, events, deadline.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            answer.Status = MessageStatus.Interrupted;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            last = answer.Fail(AssistantErrors.Upstream);
        }
        catch (AssistantModelException ex)
        {
            LogUpstream(logger, ex, turn.ConversationId);
            last = answer.Fail(AssistantErrors.Upstream);
        }
#pragma warning disable CA1031 // R11: whatever happens, the answer is stored, the lock released and the client told.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogUnexpected(logger, ex, turn.ConversationId);
            last = answer.Fail(AssistantErrors.Upstream);
        }

        try
        {
            await StoreAsync(turn, answer);
        }
#pragma warning disable CA1031 // the stream must still end cleanly
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogStoreFailed(logger, ex, turn.ConversationId);
        }

        if (answer.Status != MessageStatus.Interrupted)
        {
            await events.WriteAsync(last ?? new DoneEvent(turn.AssistantMessageId, Kebab(answer.Status), answer.StopReason, answer.Usage), CancellationToken.None);
        }

        events.Complete();
    }

    /// <summary>Returns the final event when the answer ended in an error, null when it completed.</summary>
    private async Task<StreamEvent?> LoopAsync(QuestionTurn turn, AnswerBuilder answer, ChannelWriter<StreamEvent> events, CancellationToken cancellationToken)
    {
        UserAccess? access = turn.Access;
        var offered = catalog.For(access);
        var definitions = offered.Select(ToolCatalog.Definition).ToList();
        var messages = new List<ModelMessage>(turn.History);

        for (var round = 1; ; round++)
        {
            // R8: after the last allowed round of tool calls the model must answer with what it has.
            var allowTools = round <= settings.MaxToolRounds && definitions.Count > 0;
            if (round > 1 && answer.Text.Length > 0)
            {
                answer.Text.Append("\n\n");
                await events.WriteAsync(new DeltaEvent("\n\n"), cancellationToken);
            }

            ModelTurnCompleted? completed = null;
            // A snapshot: the list keeps growing after this call.
            var request = new ModelRequest(AssistantPrompt.System, definitions, [.. messages], allowTools);
            await foreach (var item in model.StreamAsync(request, cancellationToken))
            {
                switch (item)
                {
                    case ModelTextDelta delta:
                        answer.Text.Append(delta.Text);
                        await events.WriteAsync(new DeltaEvent(delta.Text), cancellationToken);
                        break;
                    case ModelTurnCompleted done:
                        completed = done;
                        break;
                }
            }

            if (completed is null)
            {
                throw new AssistantModelException("The model stream ended without a completed turn.");
            }

            messages.Add(completed.Message);
            answer.Add(completed);

            var toolUses = completed.Message.Content.OfType<ToolUseBlock>().ToList();
            switch (completed.StopReason)
            {
                case "refusal":
                    return answer.Fail(AssistantErrors.Refused);
                case "tool_use" when toolUses.Count > 0 && round <= settings.MaxToolRounds + 1:
                    break;
                default:
                    // A turn cut by max_tokens in the middle of a tool call cannot be replayed (a tool_use without its result).
                    return toolUses.Count > 0 ? answer.Fail(AssistantErrors.Upstream) : null;
            }

            foreach (var use in toolUses)
            {
                await events.WriteAsync(new ToolEvent(use.Id, use.Name, catalog.Find(use.Name)?.Label ?? use.Name, ToolEvent.Running, null), cancellationToken);
            }

            // The rights may have changed since the question was accepted (suspended, a permission removed): read them again before any tool reads
            // data. The offered definitions stay as they are (the history names those tools); a withdrawn tool is answered as not allowed.
            access = await CurrentAccessAsync(turn.UserId, cancellationToken);
            if (access is not { CanSignIn: true })
            {
                return answer.Fail(AssistantErrors.SignedOut);
            }

            offered = catalog.For(access);
            var current = access;
            var results = await Task.WhenAll(toolUses.Select(use => ExecuteAsync(use, turn.Today, current, offered, cancellationToken)));
            foreach (var (use, outcome, ms) in results)
            {
                var status = outcome.Denied ? ToolEvent.Denied : outcome.IsError ? ToolEvent.Failed : ToolEvent.Done;
                var label = catalog.Find(use.Name)?.Label ?? use.Name;
                answer.Tools.Add(new ToolUseSummary(use.Name, label, !outcome.IsError, outcome.Denied, ms));
                await events.WriteAsync(new ToolEvent(use.Id, use.Name, label, status, ms), cancellationToken);
            }

            var resultTurn = new ModelMessage(
                ModelMessage.User,
                [.. results.Select(r => (ModelBlock)new ToolResultBlock(r.Use.Id, Cut(r.Outcome.Content), r.Outcome.IsError))]);
            messages.Add(resultTurn);
            answer.Turns.Add(resultTurn);
        }
    }

    private async Task<(ToolUseBlock Use, ToolOutcome Outcome, int Ms)> ExecuteAsync(
        ToolUseBlock use, DateOnly today, UserAccess access, IReadOnlyList<IAssistantTool> offered, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var tool = catalog.Find(use.Name);
        if (tool is null)
        {
            return (use, ToolOutcome.Invalid($"ما في أداة اسمها {use.Name}."), 0);
        }

        // Defence in depth (section 3): a tool that was not offered is refused even if the model names it.
        if (!offered.Contains(tool))
        {
            return (use, ToolOutcome.NotAllowed(tool.Permissions.First(p => !access.Has(p))), 0);
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var context = new AssistantToolContext(today, access, scope.ServiceProvider.GetRequiredService<ISender>());
            var outcome = await tool.ExecuteAsync(use.Input, context, cancellationToken);
            return (use, outcome, (int)watch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // a broken tool becomes an error result the model can explain, not a failed answer
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogToolFailed(logger, ex, use.Name);
            return (use, ToolOutcome.Invalid("صار خطأ داخلي بهالأداة. قول للمستخدم إنو المعلومة مش متاحة هلق."), (int)watch.ElapsedMilliseconds);
        }
    }

    /// <summary>R4, R12, R13: stores the answer, releases the lock and writes the audit row, in a scope of its own and without the request token.</summary>
    private async Task StoreAsync(QuestionTurn turn, AnswerBuilder answer)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditTrail>();
        var now = clock.UtcNow;

        // A chat deleted meanwhile gets no answer row, but the audit row of the data the tools read is written all the same (and it keeps
        // counting towards the daily quota, R7).
        var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == turn.ConversationId, CancellationToken.None);
        if (conversation is not null)
        {
            conversation.Finish(now);
            db.ConversationMessages.Add(ConversationMessage.Answer(turn.AssistantMessageId, turn.ConversationId, turn.Number, answer.ToDraft(), now));
        }

        audit.Data(
            AssistantQuota.AskAuditAction,
            "assistant.messages",
            turn.AssistantMessageId,
            string.Create(
                CultureInfo.InvariantCulture,
                $"status={Kebab(answer.Status)}; tools={string.Join(',', answer.Tools.Select(t => t.Denied ? t.Name + "(denied)" : t.Name))}; " +
                $"in={answer.Usage.InputTokens}; out={answer.Usage.OutputTokens}; cache_read={answer.Usage.CacheReadTokens}"),
            turn.UserId,
            turn.UserName);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>The user's rights now (the access cache is evicted the moment the user, their role or their exceptions change).</summary>
    private async Task<UserAccess?> CurrentAccessAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAccessService>().GetAsync(userId, cancellationToken);
    }

    private string Cut(string content) =>
        content.Length <= settings.MaxToolResultChars ? content : content[..settings.MaxToolResultChars] + " …[truncated: ask for fewer rows or a shorter period]";

    private static string Kebab(MessageStatus status) => ToolText.Kebab(status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Assistant model failed for conversation {ConversationId}")]
    private static partial void LogUpstream(ILogger logger, Exception exception, Guid conversationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Assistant answer failed for conversation {ConversationId}")]
    private static partial void LogUnexpected(ILogger logger, Exception exception, Guid conversationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Assistant answer of conversation {ConversationId} could not be stored")]
    private static partial void LogStoreFailed(ILogger logger, Exception exception, Guid conversationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Assistant tool {Tool} failed")]
    private static partial void LogToolFailed(ILogger logger, Exception exception, string tool);

    /// <summary>What the answer collects while the loop runs.</summary>
    private sealed class AnswerBuilder(string? modelName)
    {
        public StringBuilder Text { get; } = new();

        public List<ModelMessage> Turns { get; } = [];

        public List<ToolUseSummary> Tools { get; } = [];

        public ModelUsage Usage { get; private set; } = ModelUsage.Zero;

        public MessageStatus Status { get; set; } = MessageStatus.Complete;

        public string? StopReason { get; private set; }

        public string? Model { get; private set; } = modelName;

        public string? ErrorCode { get; private set; }

        public void Add(ModelTurnCompleted completed)
        {
            Turns.Add(completed.Message);
            Usage = Usage.Add(completed.Usage);
            StopReason = completed.StopReason;
            Model = completed.Model;
        }

        public ErrorEvent Fail(Error error)
        {
            Status = MessageStatus.Failed;
            ErrorCode = error.Code;
            return new ErrorEvent(error.Code, "تعذّر الجواب", error.Description);
        }

        public AnswerDraft ToDraft() => new(
            Text.ToString().Trim(),
            ModelTurnsJson.Serialize(Turns),
            ToolSummaries.Serialize(Tools),
            Status,
            StopReason,
            Model,
            Usage.InputTokens,
            Usage.OutputTokens,
            Usage.CacheReadTokens,
            Usage.CacheWriteTokens,
            ErrorCode);
    }
}

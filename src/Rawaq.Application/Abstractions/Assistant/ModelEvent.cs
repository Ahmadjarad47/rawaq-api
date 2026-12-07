namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>What a model call streams.</summary>
public abstract record ModelEvent;

/// <summary>A piece of the visible answer text.</summary>
public sealed record ModelTextDelta(string Text) : ModelEvent;

/// <summary>
/// The end of one model turn: the whole assistant message (to append to the history), why it stopped (<c>end_turn</c>, <c>tool_use</c>, <c>max_tokens</c>,
/// <c>refusal</c>…), the tokens and the model that answered.
/// </summary>
public sealed record ModelTurnCompleted(ModelMessage Message, string StopReason, ModelUsage Usage, string Model) : ModelEvent;

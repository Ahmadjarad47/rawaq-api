using Mediator;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>
/// What a tool call runs with: Kuwait's today, the asking user's access (a snapshot taken when the question started) and a sender of its own DI scope
/// (tool calls of one turn run in parallel, each with its own database context).
/// </summary>
public sealed record AssistantToolContext(DateOnly Today, UserAccess Access, ISender Sender);

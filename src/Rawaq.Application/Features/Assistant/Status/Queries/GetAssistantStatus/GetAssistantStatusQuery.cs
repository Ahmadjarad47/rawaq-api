using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Status.Common;

namespace Rawaq.Application.Features.Assistant.Status.Queries.GetAssistantStatus;

/// <summary>R1, R5, R7: whether the assistant is on, which model answers and the current user's limits today.</summary>
public sealed record GetAssistantStatusQuery : IQuery<AssistantStatusResponse>;

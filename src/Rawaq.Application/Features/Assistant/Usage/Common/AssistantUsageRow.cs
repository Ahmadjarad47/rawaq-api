namespace Rawaq.Application.Features.Assistant.Usage.Common;

/// <summary>Questions, tokens and failed answers of one user (or the totals, with an empty id).</summary>
public sealed record AssistantUsageRow(Guid UserId, string UserName, int Questions, long InputTokens, long OutputTokens, long CacheReadTokens, int Failed);

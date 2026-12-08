namespace Rawaq.Application.Features.Assistant.Status.Common;

/// <summary>R5, R7 for the current user.</summary>
public sealed record AssistantLimitsResponse(int DailyQuestions, int UsedToday, int MaxQuestionsPerConversation);

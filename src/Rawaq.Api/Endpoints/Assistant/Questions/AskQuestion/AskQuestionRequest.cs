namespace Rawaq.Api.Endpoints.Assistant.Questions.AskQuestion;

/// <summary>The question, in any language (the answer follows it).</summary>
public sealed record AskQuestionRequest(string? Text);

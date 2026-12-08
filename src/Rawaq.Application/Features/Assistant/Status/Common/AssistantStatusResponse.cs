namespace Rawaq.Application.Features.Assistant.Status.Common;

/// <summary><c>Enabled</c> false = no API key on the server (R1); the front end then falls back to its local rules.</summary>
public sealed record AssistantStatusResponse(bool Enabled, string? Model, AssistantLimitsResponse Limits);

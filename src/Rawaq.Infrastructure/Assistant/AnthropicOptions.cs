namespace Rawaq.Infrastructure.Assistant;

/// <summary>
/// Configuration section <c>Anthropic</c> (spec 11 section 6). <see cref="ApiKey"/> comes from user-secrets in development and the environment variable
/// <c>Anthropic__ApiKey</c> in production — never from appsettings, never logged. Without it the assistant is off (R1) and nothing fails at start-up.
/// </summary>
public sealed class AnthropicOptions
{
    public const string Section = "Anthropic";

    public string? ApiKey { get; set; }

    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary><c>low</c>, <c>medium</c> (default), <c>high</c> or <c>max</c>.</summary>
    public string Effort { get; set; } = "medium";

    public int MaxTokens { get; set; } = 16_000;

    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>Server-side fallbacks (a wrongly refused answer is re-run by a fallback model in the same call).</summary>
    public bool Fallbacks { get; set; } = true;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

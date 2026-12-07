namespace Rawaq.Api.Infrastructure;

/// <summary>A public form body with the hidden bot trap field <c>website</c>: a human leaves it empty, a bot fills it.</summary>
public interface IHoneypotRequest
{
    string? Website { get; }
}

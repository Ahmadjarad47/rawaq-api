namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>
/// R11: the model service failed (HTTP error, overload, time-out, bad key). The message is for the log; the user only sees <c>Assistant.Upstream</c>.
/// </summary>
public sealed class AssistantModelException : Exception
{
    public AssistantModelException()
    {
    }

    public AssistantModelException(string message)
        : base(message)
    {
    }

    public AssistantModelException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

namespace Rawaq.Domain.Assistant;

/// <summary>How a message ended: <c>complete</c>, <c>interrupted</c> (the client left, R13) or <c>failed</c> (the model service failed, R11).</summary>
public enum MessageStatus
{
    Complete,
    Interrupted,
    Failed,
}

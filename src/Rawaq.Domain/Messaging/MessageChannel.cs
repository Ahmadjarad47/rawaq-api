namespace Rawaq.Domain.Messaging;

/// <summary>How an outbound message leaves: a wa.me link an employee opens (<see cref="Manual"/>), the WhatsApp Cloud API or e-mail.</summary>
public enum MessageChannel
{
    Manual = 0,
    Whatsapp = 1,
    Email = 2,
}

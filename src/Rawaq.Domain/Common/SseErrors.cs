namespace Rawaq.Domain.Common;

/// <summary>Errors of the SSE endpoints.</summary>
public static class SseErrors
{
    /// <summary>R6.</summary>
    public static readonly Error TicketInvalid = Error.Unauthorized(
        "Sse.TicketInvalid", "تذكرة البث مفقودة أو منتهية أو مستعملة. اطلب تذكرة جديدة.");
}

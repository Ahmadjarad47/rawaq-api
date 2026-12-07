namespace Rawaq.Domain.Crm;

/// <summary>
/// One line of the activity log (<c>crm.activities</c>): append only, written by the server in the caller's transaction (R8). It is not an
/// <c>Entity</c>: it has no version and no audit (it is itself a log), and it outlives the thing it talks about (no foreign key to it).
/// </summary>
public sealed class Activity
{
    public const int TextMaxLength = 300;
    public const int RefMaxLength = 40;

    private Activity()
    {
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public DateTimeOffset At { get; private set; }

    public ActivityKind Kind { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public string? TextEn { get; private set; }

    /// <summary>The human number of the subject (<c>ORD-2026-00028</c>, <c>Q-0007</c>).</summary>
    public string? Ref { get; private set; }

    /// <summary>The SSE and cache topic of the subject (<c>orders</c>, <c>quotes</c>).</summary>
    public string? Topic { get; private set; }

    public Guid? EntityId { get; private set; }

    /// <summary>Null for the system and for an anonymous visitor.</summary>
    public Guid? ActorId { get; private set; }

    public static Activity Create(
        DateTimeOffset at, ActivityKind kind, string text, string? textEn, string? @ref, string? topic, Guid? entityId, Guid? actorId, Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.CreateVersion7(),
            At = at,
            Kind = kind,
            Text = Trim(text, TextMaxLength)!,
            TextEn = Trim(textEn, TextMaxLength),
            Ref = Trim(@ref, RefMaxLength),
            Topic = topic,
            EntityId = entityId,
            ActorId = actorId,
        };

    private static string? Trim(string? text, int max) => text is null ? null : text.Length <= max ? text : text[..max];
}

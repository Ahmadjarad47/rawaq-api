using System.Text.RegularExpressions;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Domain.Messaging;

/// <summary>
/// An internal notification for staff (<c>messaging.notifications</c>, spec 18): one row aimed at a permission and/or a user. Who sees it is decided when it is read (R4), never copied per user.
/// A bad draft (no audience, unknown permission, link outside <c>/admin/</c>) is a programming error and throws (R2, R3); texts that are too long are cut with an ellipsis.
/// </summary>
public sealed partial class Notification : Entity
{
    public const int TitleMaxLength = 120;
    public const int BodyMaxLength = 1000;
    public const int KindMaxLength = 41;
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private Notification()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public string Severity { get; private set; } = NotificationSeverities.Info;

    public string TitleAr { get; private set; } = string.Empty;

    public string TitleEn { get; private set; } = string.Empty;

    public string BodyAr { get; private set; } = string.Empty;

    public string BodyEn { get; private set; } = string.Empty;

    public string? Link { get; private set; }

    public string? SubjectType { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? AudiencePermission { get; private set; }

    public Guid? AudienceUserId { get; private set; }

    public string? DedupeKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>The kind pattern of the database CHECK.</summary>
    public static bool IsValidKind(string? kind) => kind is not null && KindPattern().IsMatch(kind);

    public static Notification Create(
        string kind, string severity, string titleAr, string titleEn, string bodyAr, string bodyEn, string? link,
        string? audiencePermission, Guid? audienceUserId, string? subjectType, Guid? subjectId, string? dedupeKey, DateTimeOffset now)
    {
        if (!IsValidKind(kind))
        {
            throw new ArgumentException($"Notification kind '{kind}' is not a lower-case slug.", nameof(kind));
        }

        if (!NotificationSeverities.All.Contains(severity))
        {
            throw new ArgumentException($"Unknown severity '{severity}'.", nameof(severity));
        }

        if (audiencePermission is null && audienceUserId is null)
        {
            throw new ArgumentException("A notification needs an audience: a permission or a user.", nameof(audiencePermission));
        }

        if (audiencePermission is not null && !Permissions.IsKnown(audiencePermission))
        {
            throw new ArgumentException($"Unknown permission '{audiencePermission}'.", nameof(audiencePermission));
        }

        if (link is not null && !link.StartsWith("/admin/", StringComparison.Ordinal))
        {
            throw new ArgumentException("A notification link must start with /admin/.", nameof(link));
        }

        return new Notification
        {
            Kind = kind,
            Severity = severity,
            TitleAr = Cut(titleAr, TitleMaxLength, 1),
            TitleEn = Cut(titleEn, TitleMaxLength, 1),
            BodyAr = Cut(bodyAr, BodyMaxLength, 0),
            BodyEn = Cut(bodyEn, BodyMaxLength, 0),
            Link = link,
            SubjectType = subjectType,
            SubjectId = subjectId,
            AudiencePermission = audiencePermission,
            AudienceUserId = audienceUserId,
            DedupeKey = dedupeKey,
            CreatedAt = now,
            ExpiresAt = now + Retention,
        };
    }

    /// <summary>R3: the text cut to <paramref name="max"/> characters (the last one is an ellipsis); a title is never empty.</summary>
    public static string Cut(string? text, int max, int min)
    {
        var value = (text ?? string.Empty).Trim();
        if (value.Length == 0 && min > 0)
        {
            return "…";
        }

        return value.Length <= max ? value : value[..(max - 1)] + "…";
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{1,40}$")]
    private static partial Regex KindPattern();
}

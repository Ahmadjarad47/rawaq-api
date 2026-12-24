namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>
/// A message to render from a template and queue. <see cref="Lang"/> null takes the customer message language of the settings; <see cref="DedupeKey"/> makes the call idempotent;
/// <see cref="PreferEmail"/> asks for the e-mail channel when the template, the recipient and the SMTP setup allow it (R11), <see cref="EmailOnly"/> queues nothing when they do not, <see cref="EmailHold"/> keeps an e-mail back for a while
/// so the office can cancel it, and <see cref="EmailSubject"/> replaces the subject of the template.
/// </summary>
public sealed record CustomerMessageDraft(
    string TemplateCode,
    MessageRecipient To,
    IReadOnlyDictionary<string, string> Vars,
    string? Lang = null,
    string? SubjectType = null,
    Guid? SubjectId = null,
    string? DedupeKey = null,
    bool PreferEmail = false,
    bool EmailOnly = false,
    TimeSpan? EmailHold = null,
    string? EmailSubject = null);

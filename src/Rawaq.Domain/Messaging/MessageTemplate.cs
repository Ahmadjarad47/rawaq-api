using System.Text.RegularExpressions;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Messaging;

/// <summary>
/// A message template (<c>messaging.message_templates</c>, spec 18). The templates exist in code (every part registers its own, R6): the admin edits the text and the active flag only.
/// <see cref="Code"/> is the stable name (unique); <see cref="Variables"/> are the only placeholders the texts may use (R7).
/// </summary>
public sealed partial class MessageTemplate : AuditableEntity
{
    public const int SubjectMaxLength = 120;
    public const int WhatsappNameMaxLength = 64;

    private MessageTemplate()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string BodyAr { get; private set; } = string.Empty;

    public string BodyEn { get; private set; } = string.Empty;

    public string? EmailSubjectAr { get; private set; }

    public string? EmailSubjectEn { get; private set; }

    public string? WhatsappTemplateName { get; private set; }

    public string[] Variables { get; private set; } = [];

    public bool Active { get; private set; } = true;

    public short OwnerPart { get; private set; }

    public static bool IsValidCode(string? code) => code is not null && CodePattern().IsMatch(code);

    /// <summary>A template as its part registered it (the starting texts).</summary>
    public static MessageTemplate Create(
        string code, short ownerPart, string nameAr, string nameEn, string bodyAr, string bodyEn, IEnumerable<string> variables, string? emailSubjectAr, string? emailSubjectEn)
    {
        if (!IsValidCode(code))
        {
            throw new ArgumentException($"Template code '{code}' is not a lower-case slug.", nameof(code));
        }

        return new MessageTemplate
        {
            Code = code,
            OwnerPart = ownerPart,
            NameAr = nameAr,
            NameEn = nameEn,
            BodyAr = bodyAr,
            BodyEn = bodyEn,
            Variables = [.. variables],
            EmailSubjectAr = emailSubjectAr,
            EmailSubjectEn = emailSubjectEn,
            Active = true,
        };
    }

    /// <summary>R7: <c>bodyAr</c>/<c>bodyEn</c> (1 to 1000), <c>emailSubject</c> (over 120), <c>whatsappTemplateName</c> (not a Meta template name), <c>unknownVariable:{x}</c>.</summary>
    public IReadOnlyList<string> FailedRules(string? bodyAr, string? bodyEn, string? subjectAr, string? subjectEn, string? whatsappName)
    {
        var failed = new List<string>();
        if (bodyAr?.Trim().Length is not (> 0 and <= TemplateText.MaxLength))
        {
            failed.Add("bodyAr");
        }

        if (bodyEn?.Trim().Length is not (> 0 and <= TemplateText.MaxLength))
        {
            failed.Add("bodyEn");
        }

        if ((subjectAr?.Trim().Length ?? 0) > SubjectMaxLength || (subjectEn?.Trim().Length ?? 0) > SubjectMaxLength)
        {
            failed.Add("emailSubject");
        }

        if (!string.IsNullOrWhiteSpace(whatsappName) && !WhatsappNamePattern().IsMatch(whatsappName.Trim()))
        {
            failed.Add("whatsappTemplateName");
        }

        foreach (var name in TemplateText.Variables(bodyAr).Concat(TemplateText.Variables(bodyEn)).Concat(TemplateText.Variables(subjectAr)).Concat(TemplateText.Variables(subjectEn)).Distinct(StringComparer.Ordinal))
        {
            if (!Variables.Contains(name, StringComparer.Ordinal))
            {
                failed.Add($"unknownVariable:{name}");
            }
        }

        return failed;
    }

    public Result Update(string? bodyAr, string? bodyEn, string? subjectAr, string? subjectEn, string? whatsappName, bool active)
    {
        if (FailedRules(bodyAr, bodyEn, subjectAr, subjectEn, whatsappName) is { Count: > 0 } failed)
        {
            return MessageErrors.TemplateInvalid(failed);
        }

        BodyAr = bodyAr!.Trim();
        BodyEn = bodyEn!.Trim();
        EmailSubjectAr = Clean(subjectAr);
        EmailSubjectEn = Clean(subjectEn);
        WhatsappTemplateName = Clean(whatsappName);
        Active = active;
        return Result.Success();
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex("^[a-z][a-z0-9-]{1,40}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,63}$")]
    private static partial Regex WhatsappNamePattern();
}

using System.Text;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>
/// The first daily task (R18, R20): one notification for everyone with <c>dashboard.view</c> (dedupe key <c>digest:{day}</c>), and, when <c>digest_email</c> is on and SMTP is, one e-mail for each
/// of those users. Rule based, no AI.
/// </summary>
internal sealed class DigestTask(DigestBuilder builder, INotifier notifier, IApplicationDbContext db, IAccessService access, ICustomerMessenger messenger, IMessagingChannels channels) : IDailyTask
{
    public const string TaskCode = "digest";

    public string Code => TaskCode;

    public LocalizedText Name => new("ملخص الصبح", "Morning digest");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.DigestEnabled, s.DigestEmail }).FirstAsync(ct);
        if (!settings.DigestEnabled)
        {
            return new DailyTaskResult("الملخص مطفي");
        }

        var digest = await builder.BuildAsync(day, ct);
        var quiet = digest.Blocks.Count == 0;
        var (bodyAr, bodyEn) = quiet ? ("يوم هادي، ما في شي مستعجل", "A quiet day, nothing urgent") : (Join(digest, true), Join(digest, false));
        await notifier.NotifyAsync(
            new NotificationDraft(
                "digest", digest.Severity, new LocalizedText("ملخص اليوم", "Today's digest"), new LocalizedText(bodyAr, bodyEn), "/admin/dashboard",
                Permissions.DashboardView, null, DedupeKey: $"digest:{day:yyyy-MM-dd}"),
            ct);

        var emails = 0;
        if (settings.DigestEmail && channels.EmailEnabled)
        {
            var users = await db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active && u.DeletedAt == null && u.Email != "").Select(u => new { u.Id, u.Name, u.Email }).ToListAsync(ct);
            foreach (var user in users)
            {
                if (await access.GetAsync(user.Id, ct) is not { } granted || !granted.Has(Permissions.DashboardView))
                {
                    continue;
                }

                var result = await messenger.QueueAsync(
                    new CustomerMessageDraft(
                        BuiltInTemplates.DigestEmail, new MessageRecipient(user.Name, null, user.Email),
                        new Dictionary<string, string> { ["day"] = $"{day:yyyy-MM-dd}", ["summary"] = bodyAr }, "ar", DedupeKey: $"digest-email:{day:yyyy-MM-dd}:{user.Id}", PreferEmail: true),
                    ct);
                if (result.Outcome == QueueOutcome.Queued)
                {
                    emails++;
                }
            }
        }
        return new DailyTaskResult(quiet ? $"يوم هادي، {emails} إيميل" : $"{digest.Blocks.Count} أقسام، {emails} إيميل");
    }

    private static string Join(DigestResponse digest, bool arabic)
    {
        var text = new StringBuilder();
        foreach (var block in digest.Blocks)
        {
            text.Append(arabic ? block.Title.Ar : block.Title.En).Append(": ").AppendJoin(" | ", block.Lines.Take(1).Select(l => arabic ? l.Ar : l.En)).Append('\n');
        }

        return text.ToString().TrimEnd();
    }
}

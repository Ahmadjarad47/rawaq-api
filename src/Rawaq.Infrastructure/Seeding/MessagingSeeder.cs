using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// Part 18 seeding (spec 18 section 6). Always: the templates every part registered that the table lacks (an admin's edit is never overwritten, R6). Development only (<c>Seed:Demo=true</c>): six notifications
/// for different permissions (one read by the first user) and five outbound messages in every state, each group while its table is empty.
/// </summary>
public sealed class MessagingSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IEnumerable<IMessageTemplateSource> sources, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "messaging:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var demo = configuration.GetValue<bool>("Seed:Demo");
        if (demo && !environment.AllowsDemoData())
        {
            throw new InvalidOperationException("Seed:Demo is allowed only in Development.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            var existing = await db.MessageTemplates.Select(t => t.Code).ToListAsync(token);
            foreach (var definition in sources.SelectMany(s => s.Templates).Where(d => !existing.Contains(d.Code)))
            {
                db.MessageTemplates.Add(MessageTemplate.Create(
                    definition.Code, (short)definition.OwnerPart, definition.Name.Ar, definition.Name.En, definition.Body.Ar, definition.Body.En, definition.Variables,
                    definition.EmailSubject?.Ar, definition.EmailSubject?.En));
                existing.Add(definition.Code);
            }

            await db.SaveChangesAsync(token);
            if (!demo)
            {
                return Result.Success();
            }

            if (!await db.Notifications.AnyAsync(token))
            {
                await SeedNotificationsAsync(token);
            }

            if (!await db.OutboundMessages.AnyAsync(token))
            {
                await SeedMessagesAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Messaging seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedNotificationsAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        Notification Make(string kind, string severity, string ar, string en, string bodyAr, string bodyEn, string? link, string permission, int minutesAgo) =>
            Notification.Create(kind, severity, ar, en, bodyAr, bodyEn, link, permission, null, null, null, null, now.AddMinutes(-minutesAgo));
        var seeds = new[]
        {
            Make("order-overdue", "bad", "طلبات متأخرة", "Overdue orders", "يوجد طلبان تجاوزا موعد التسليم.", "Two orders are past their due date.", "/admin/orders", "orders.view", 20),
            Make("stock-low", "warn", "مخزون ناقص", "Low stock", "ثلاث مواد تحت الحد الأدنى.", "Three items are under their minimum.", "/admin/stock", "stock.view", 55),
            Make("quote-new", "info", "عرض سعر جديد", "New quote", "وصل عرض سعر جديد من الموقع.", "A new quote arrived from the site.", "/admin/quotes", "quotes.view", 95),
            Make("delivery-today", "info", "مهام التوصيل اليوم", "Today's deliveries", "ثلاث مهام توصيل مجدولة اليوم.", "Three deliveries are scheduled today.", "/admin/delivery", "delivery.view", 180),
            Make("quality-fail", "warn", "فحص جودة فاشل", "Failed inspection", "فشل فحص طلب في مرحلة التجميع.", "An order failed inspection at assembly.", "/admin/quality", "quality.view", 400),
            Make("digest", "info", "ملخص اليوم", "Today's digest", "يوم هادي، ما في شي مستعجل", "A quiet day, nothing urgent", "/admin/dashboard", "dashboard.view", 1000),
        };
        db.Notifications.AddRange(seeds);
        await db.SaveChangesAsync(cancellationToken);

        if (await db.Users.OrderBy(u => u.CreatedAt).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken) is { } userId)
        {
            db.NotificationReads.Add(new NotificationRead(seeds[^1].Id, userId, now));
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedMessagesAsync(CancellationToken cancellationToken)
    {
        var customers = await db.Customers.AsNoTracking().OrderBy(c => c.Name).Take(5).Select(c => new { c.Id, c.Name, c.Phone }).ToListAsync(cancellationToken);
        if (customers.Count < 5)
        {
            return;
        }

        var now = clock.UtcNow;
        OutboundMessage Make(int index, MessageChannel channel, int minutesAgo)
        {
            var c = customers[index];
            return OutboundMessage.Queue(
                BuiltInSeedCode, c.Id, c.Name, c.Phone, PhoneNormalizer.ToDigits(c.Phone), null, "ar", channel,
                $"مرحبا {c.Name}، طلبك جاهز للتسليم — رواق", null, null, null, null, now.AddMinutes(-minutesAgo), null);
        }

        var queued = Make(0, MessageChannel.Manual, 10);
        var sent = Make(1, MessageChannel.Manual, 90);
        var failed = Make(2, MessageChannel.Whatsapp, 200);
        var cancelled = Make(3, MessageChannel.Manual, 300);
        var queuedApi = Make(4, MessageChannel.Whatsapp, 5);
        db.OutboundMessages.AddRange(queued, sent, failed, cancelled, queuedApi);
        await db.SaveChangesAsync(cancellationToken);

        sent.MarkSent(now.AddMinutes(-80), null);
        for (var i = 0; i < OutboundMessage.MaxAttempts; i++)
        {
            failed.RecordFailure("WhatsApp 500: server error", now.AddMinutes(-190));
        }

        cancelled.Cancel();
        await db.SaveChangesAsync(cancellationToken);
    }

    private const string BuiltInSeedCode = "general";
}

public static class MessagingSeedingExtensions
{
    /// <summary>Adds the missing templates always and the development notifications and messages (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedMessagingAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MessagingSeeder>().SeedAsync(cancellationToken);
    }
}

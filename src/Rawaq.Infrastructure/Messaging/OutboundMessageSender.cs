using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>
/// R22: sends the queued <c>whatsapp</c> and <c>email</c> messages. It takes them with <c>FOR UPDATE SKIP LOCKED</c> (two instances never take the same one), tries each up to three times
/// with a growing wait (1, 5, 30 minutes) and keeps the error in <c>last_error</c>. A manual message is never touched.
/// </summary>
public sealed partial class OutboundMessageSender(
    IServiceScopeFactory scopes, IOptions<MessagingOptions> options, IOptions<EventsOptions> events, ILogger<OutboundMessageSender> logger) : BackgroundService
{
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!events.Value.ProcessorEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, options.Value.SenderIntervalSeconds)), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }

    /// <summary>One pass: returns how many messages were tried.</summary>
    public async Task<int> TickAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var channels = scope.ServiceProvider.GetServices<IMessageChannel>().ToList();
        var tried = 0;

        var result = await db.InTransactionAsync(async token =>
        {
            var now = clock.UtcNow;
            var ids = await db.Database.SqlQuery<Guid>(
                $"""
                SELECT id AS "Value" FROM messaging.outbound_messages
                WHERE status = 'queued' AND channel IN ('whatsapp', 'email') AND (next_attempt_at IS NULL OR next_attempt_at <= {now})
                ORDER BY queued_at, id LIMIT {BatchSize} FOR UPDATE SKIP LOCKED
                """).ToListAsync(token);
            if (ids.Count == 0)
            {
                return Result.Success();
            }

            var messages = await db.OutboundMessages.Where(m => ids.Contains(m.Id)).ToListAsync(token);
            var templateCodes = messages.Select(m => m.TemplateCode).OfType<string>().Distinct().ToList();
            var whatsappNames = await db.MessageTemplates.AsNoTracking().Where(t => templateCodes.Contains(t.Code)).ToDictionaryAsync(t => t.Code, t => t.WhatsappTemplateName, token);
            foreach (var message in messages)
            {
                tried++;
                var channel = channels.FirstOrDefault(c => c.Channel == message.Channel);
                var outcome = channel is null
                    ? new ChannelSendResult(false, "القناة غير مفعّلة.")
                    : await channel.SendAsync(message, message.TemplateCode is { } code && whatsappNames.TryGetValue(code, out var name) ? name : null, token);
                if (outcome.Succeeded)
                {
                    message.RecordDelivered(clock.UtcNow);
                }
                else
                {
                    message.RecordFailure(outcome.Error ?? "failed", clock.UtcNow);
                }
            }

            await db.SaveChangesAsync(token);
            return Result.Success();
        }, cancellationToken);

        return result.IsSuccess ? tried : 0;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbound message sender failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Rawaq.Application.Abstractions.Notifications;

using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Messaging;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>A channel that records what it was asked to send and can be told to fail.</summary>
public sealed class FakeChannel(MessageChannel channel) : IMessageChannel
{
    public MessageChannel Channel => channel;

    public bool Fail { get; set; }

    public List<(Guid Id, string To, string Body, string? Subject, string? TemplateName)> Sent { get; } = [];

    public Task<ChannelSendResult> SendAsync(OutboundMessage message, string? whatsappTemplateName, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            return Task.FromResult(new ChannelSendResult(false, "HTTP 500"));
        }

        Sent.Add((message.Id, message.ToEmail ?? message.ToPhoneDigits ?? string.Empty, message.Body, message.EmailSubject, whatsappTemplateName));
        return Task.FromResult(new ChannelSendResult(true, null));
    }
}

/// <summary>A daily task that fails a given number of times and then works (the retry scenario).</summary>
public sealed class FlakyTask(int failures) : IDailyTask
{
    private int _failed;

    public string Code => "flaky-test";

    public LocalizedText Name => new("مهمة تجريبية", "Flaky test task");

    public Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct) =>
        _failed++ < failures ? throw new InvalidOperationException("boom") : Task.FromResult(new DailyTaskResult("ok"));
}

/// <summary>Builds a second API instance with its own clock, optional outgoing channels and extra daily tasks.</summary>
public static class MessagingHosts
{
    /// <summary>Today in Kuwait at the given hour (a fixed instant, so a test knows what "after the hour" means).</summary>
    public static FakeTimeProvider ClockAt(int hour, int minute = 0) =>
        new(DateTimeOffset.Parse($"{IdentityApi.KuwaitToday()}T{hour:00}:{minute:00}:00+03:00", System.Globalization.CultureInfo.InvariantCulture));

    public static WebApplicationFactory<Program> Host(
        ApiFactory factory, FakeTimeProvider clock, FakeChannel? whatsapp = null, FakeChannel? email = null, FlakyTask? extraTask = null) =>
        factory.CreateHost(configure: builder =>
        {
            if (whatsapp is not null)
            {
                builder.UseSetting("Messaging:WhatsApp:Enabled", "true");
                builder.UseSetting("Messaging:WhatsApp:PhoneNumberId", "1234");
                builder.UseSetting("Messaging:WhatsApp:AccessToken", "test-token");
            }

            if (email is not null)
            {
                builder.UseSetting("Messaging:Smtp:Enabled", "true");
                builder.UseSetting("Messaging:Smtp:Host", "smtp.test");
                builder.UseSetting("Messaging:Smtp:FromAddress", "no-reply@rawaq.test");
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
                services.RemoveAll<IMessageChannel>();
                if (whatsapp is not null)
                {
                    services.AddSingleton<IMessageChannel>(whatsapp);
                }

                if (email is not null)
                {
                    services.AddSingleton<IMessageChannel>(email);
                }

                if (extraTask is not null)
                {
                    services.AddSingleton(extraTask);
                    services.AddScoped<IDailyTask>(sp => sp.GetRequiredService<FlakyTask>());
                }
            });
        });

    /// <summary>The channel flags are process wide (the settings response reads them): put them back after a test that switched a channel on.</summary>
    public static void ResetChannelFlags()
    {
        MessagingChannelStatus.WhatsApp = false;
        MessagingChannelStatus.Email = false;
    }
}

using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// The customer message of a stage an order reaches: its template, the last part of its dedupe key, its switch in the settings, and whether it goes by e-mail only. Production, quality and delivered are e-mail only
/// (a customer without an e-mail must not fill the office's list of WhatsApp messages to send by hand) unless an employee asks for them.
/// </summary>
internal sealed record TrackingStageMessage(int Stage, string Template, string KeyPart, Func<TrackingSettings, bool> Enabled, bool EmailOnly)
{
    private static readonly TrackingStageMessage[] All =
    [
        new(OrderStages.Production, TrackingTemplates.Production, "production", s => s.MsgProduction, true),
        new(OrderStages.Quality, TrackingTemplates.Quality, "quality", s => s.MsgQuality, true),
        new(OrderStages.Ready, TrackingTemplates.Ready, "ready", s => s.MsgReady, false),
        new(OrderStages.Delivered, TrackingTemplates.Delivered, "delivered", s => s.MsgDelivered, true),
        new(OrderStages.Installed, TrackingTemplates.Installed, "installed", s => s.MsgInstalled, false),
    ];

    /// <summary>The message of a stage; null for the first one (the order's own "received" message covers it).</summary>
    public static TrackingStageMessage? For(int stage) => All.FirstOrDefault(m => m.Stage == stage);

    /// <summary>The templates of the stages above this one: what is no longer true when an order goes back to it.</summary>
    public static IReadOnlyList<string> TemplatesAbove(int stage) => [.. All.Where(m => m.Stage > stage).Select(m => m.Template)];

    public string Key(Guid orderId) => TrackingKeys.Stage(orderId, KeyPart);
}

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateTracking;

/// <summary>Order tracking settings (part 27): the four automatic customer messages and whether the public page shows the payment state and the remaining amount.</summary>
public sealed record UpdateTrackingRequest(bool MsgCreated, bool MsgReady, bool MsgScheduled, bool MsgInstalled, bool ShowBalance);

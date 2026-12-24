namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// What the customer would get if the order moved to a stage now. <c>Status</c>: <c>ready</c> (a message can go), <c>none</c> (the stage has none, or it is a step back), <c>duplicate</c> (already told), <c>cancelled</c>,
/// <c>link-off</c>, <c>template-inactive</c>, <c>no-recipient</c> or <c>too-long</c>. <c>SendByDefault</c> is what the settings would do. <c>Html</c> is the e-mail as it will look (channel <c>email</c> only).
/// </summary>
public sealed record StageMessagePreviewResponse(
    int Stage, string Status, bool SendByDefault, string? Channel, string? ToEmail, string? Subject, string? Body, string? Html, int HoldMinutes)
{
    public static StageMessagePreviewResponse Without(int stage, string status) => new(stage, status, false, null, null, null, null, null, 0);
}

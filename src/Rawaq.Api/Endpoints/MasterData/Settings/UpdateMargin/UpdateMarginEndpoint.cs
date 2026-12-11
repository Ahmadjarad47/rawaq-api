using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateMargin;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateMargin;

internal sealed class UpdateMarginEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/margin", async (UpdateMarginRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateMarginCommand(new MarginSettings(r.MinMarginPercent, r.LookbackDays, r.CostFromReceipt), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.AccountingEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات تنبيه الهامش (accounting.edit، If-Match بنسخة المستند). 400 Settings.MarginInvalid مع failedRules")
            .WithDescription("minMarginPercent 0..90 (منزلتان)، lookbackDays 1..365، costFromReceipt (استلام أمر الشراء يحدّث تكلفة المادة لآخر سعر شراء). failedRules: min, lookback. الرد SettingsResponse وفيه margin:{minMarginPercent, lookbackDays, costFromReceipt}.");
}

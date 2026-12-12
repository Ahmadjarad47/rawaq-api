using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Features.MasterData.Settings.Queries.GetSettings;

namespace Rawaq.Api.Endpoints.MasterData.Settings.GetSettings;

internal sealed class GetSettingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("settings", async (HttpResponse response, IUserContext user, IPermissionResolver permissions, ISender sender, CancellationToken ct) =>
            {
                // The cached document carries the commission rates; a caller without accounting.view gets it as null (part 24).
                var result = await sender.Send(new GetSettingsQuery(), ct);
                if (result.IsSuccess && result.Value.Commission is not null && !await CommissionAccess.CanSeeAsync(user, permissions, ct))
                {
                    result = result.Value with { Commission = null };
                }

                return result.ToETagResult(response, s => s.Version);
            })
            .WithTags(MasterDataTags.Settings)
            .WithSummary("مستند الإعدادات (أي مستخدم مسجّل): المقاسات، المقاسات الجاهزة، التواصل، أيام وساعات العمل (ETag)")
            .WithDescription("يضاف commission:{ deliveryPerJob, installationPerJob } لأصحاب accounting.view فقط (null لغيرهم).");
}

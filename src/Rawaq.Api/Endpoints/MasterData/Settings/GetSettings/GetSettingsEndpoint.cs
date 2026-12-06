using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Queries.GetSettings;

namespace Rawaq.Api.Endpoints.MasterData.Settings.GetSettings;

internal sealed class GetSettingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("settings", async (HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSettingsQuery(), ct)).ToETagResult(response, s => s.Version))
            .WithTags(MasterDataTags.Settings)
            .WithSummary("مستند الإعدادات (أي مستخدم مسجّل): المقاسات، المقاسات الجاهزة، التواصل، أيام وساعات العمل (ETag)");
}

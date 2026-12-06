using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookups;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.GetLookups;

internal sealed class GetLookupsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("lookups", async (string? kind, bool? active, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLookupsQuery(kind, active), ct)).ToHttpResult())
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("القوائم (أي مستخدم مسجّل). kind (kebab-case) و active اختياريان، مرتّبة بالترتيب ثم الرمز");
}

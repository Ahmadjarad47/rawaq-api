using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupUsage;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.GetLookupUsage;

internal sealed class GetLookupUsageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("lookups/usage", async (string kind, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLookupUsageQuery(kind), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupView)
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("أين يُستعمل كل عنصر من نوع معيّن: { الرمز: [{source, n}] } (غير مكاش)");
}

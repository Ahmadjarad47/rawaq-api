using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Commands.ReorderLookups;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.ReorderLookups;

internal sealed class ReorderLookupsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("lookups/reorder", async (ReorderLookupsRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReorderLookupsCommand(r.Kind ?? string.Empty, r.Ids ?? []), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("إعادة ترتيب نوع: الترتيب = ترتيب ids (1، 2، 3...). بدون If-Match");
}

using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupById;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.GetLookupById;

internal sealed class GetLookupByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("lookups/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLookupByIdQuery(id), ct)).ToETagResult(response, l => l.Version))
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("عنصر واحد (ETag)");
}

using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.Digest.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Digest.Queries.GetDigest;

internal sealed class GetDigestQueryHandler(DigestBuilder builder, IClock clock) : IQueryHandler<GetDigestQuery, DigestResponse>
{
    public async ValueTask<Result<DigestResponse>> Handle(GetDigestQuery query, CancellationToken cancellationToken) =>
        await builder.BuildAsync(query.Day ?? clock.Today, cancellationToken);
}

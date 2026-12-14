using Mediator;
using Rawaq.Api.Endpoints.Operations.Tech.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.ChangeTechJobStatus;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.ChangeTechJobStatus;

internal sealed class ChangeTechJobStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/jobs/{id:guid}/status", async (Guid id, TechJobStatusRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                if (!http.Request.TryReadIdempotencyKey(out var key, out var keyProblem))
                {
                    return keyProblem!;
                }

                return (await sender.Send(new ChangeTechJobStatusCommand(id, r.Status, version, key), ct)).ToTechResult(http.Response, j => j.Version);
            })
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: تغيير حالة مهمة (delivery.edit، If-Match، Idempotency-Key اختياري) بقواعد 08 و15")
            .WithDescription("200 المهمة متل GET + ETag. نفس Idempotency-Key لنفس المهمة ← 200 بالحالة الحالية مع Idempotent-Replay: true وما بيتغيّر شي (حتى لو If-Match قديم)؛ مفتاح مستعمل لشي تاني ← 409 Tech.KeyReused؛ مش uuid ← 400 Tech.KeyInvalid. 409 Job.InvalidTransition / Job.SignatureRequired / Job.OrderCancelled، 412، 428، مهمة فريق تاني ← 404.");
}

using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateContact;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateContact;

internal sealed class UpdateContactEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/contact", async (UpdateContactRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateContactCommand(new ContactInfo(r.Phone ?? string.Empty, r.Whatsapp ?? string.Empty, r.Email ?? string.Empty), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("بيانات التواصل (If-Match بنسخة المستند). 400 Settings.ContactInvalid مع failedRules: phone, whatsapp, email");
}

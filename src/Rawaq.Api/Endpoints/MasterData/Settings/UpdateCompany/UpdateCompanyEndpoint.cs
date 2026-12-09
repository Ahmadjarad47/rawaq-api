using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateCompany;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateCompany;

internal sealed class UpdateCompanyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/company", async (UpdateCompanyRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateCompanyCommand(
                        new CompanyInfo(r.NameAr ?? string.Empty, r.NameEn ?? string.Empty, r.AddressAr ?? string.Empty, r.AddressEn ?? string.Empty, r.CrNo, r.NoteAr, r.NoteEn), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("بيانات الشركة للمستندات (setup.edit، If-Match بنسخة المستند). 400 Settings.CompanyInvalid مع failedRules: name, address, crNo, note");
}

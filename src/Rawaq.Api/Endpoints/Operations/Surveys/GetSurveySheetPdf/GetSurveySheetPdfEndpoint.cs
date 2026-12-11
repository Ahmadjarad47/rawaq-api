using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveySheetPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.GetSurveySheetPdf;

internal sealed class GetSurveySheetPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("surveys/{id:guid}/sheet.pdf", async (Guid id, string? lang, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSurveySheetPdfQuery(id, lang), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("ورقة القياس PDF (quotes.view): lang=ar|en، inline، بدون أسعار")
            .WithDescription("SRV-YYYY-NNNNN.pdf. المسودة بعلامة مائية، والمحوَّل بشارة رقم العرض. 409 Survey.Cancelled للملغى. lang غير ar/en 400 Document.InvalidLang.");
}

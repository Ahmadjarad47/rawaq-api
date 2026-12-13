using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Queries.GetJobCardPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.GetJobCardPdf;

internal sealed class GetJobCardPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("jobs/{id:guid}/card.pdf", async (Guid id, string? lang, ISender sender, CancellationToken ct) => (await sender.Send(new GetJobCardPdfQuery(id, lang), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.JobCards)
            .WithSummary("بطاقة الشغل QR لمهمة PDF (delivery.view): lang=ar|en، inline، بدون أسعار")
            .WithDescription("job-ORD-YYYY-NNNNN-delivery|installation.pdf: العميل والعنوان والموعد والفريق والأبواب (مع أكواد الوحدات بعد التركيب) والملاحظات وقائمة تحقق وخانات توقيع، وQR يحمل {PublicSite:BaseUrl}/tech/jobs/{id} فقط. 404 Job.NotFound، 400 Document.InvalidLang.");
}

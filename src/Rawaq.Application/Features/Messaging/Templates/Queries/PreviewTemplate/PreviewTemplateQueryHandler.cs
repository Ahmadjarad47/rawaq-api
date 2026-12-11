using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Templates.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Templates.Queries.PreviewTemplate;

internal sealed class PreviewTemplateQueryHandler(IApplicationDbContext db, TemplateStore templates) : IQueryHandler<PreviewTemplateQuery, PreviewResponse>
{
    public async ValueTask<Result<PreviewResponse>> Handle(PreviewTemplateQuery query, CancellationToken cancellationToken)
    {
        var template = await templates.FindAsync(query.Code, cancellationToken);
        if (template is null)
        {
            return MessageErrors.TemplateNotFound;
        }

        var company = await db.AppSettings.AsNoTracking().Select(s => query.Lang == "en" ? s.CompanyNameEn : s.CompanyNameAr).FirstAsync(cancellationToken);
        var text = (query.Lang == "en" ? query.BodyEn : query.BodyAr) ?? template.BodyFor(query.Lang);
        var values = template.Variables.ToDictionary(v => v, v => v switch
        {
            "customerName" => query.Lang == "en" ? "Ahmad" : "أحمد",
            "companyName" => company,
            _ => $"‹{v}›",
        });
        foreach (var (name, value) in query.Vars ?? new Dictionary<string, string>())
        {
            values[name] = value;
        }

        var body = TemplateText.Render(text, values).Trim();
        return new PreviewResponse(body, body.Length);
    }
}

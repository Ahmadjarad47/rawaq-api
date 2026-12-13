using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>Source <c>survey-openings</c> for a product delete (spec 21, S21.19): the openings that suggest the product (index <c>ix_survey_openings_product</c>).</summary>
internal sealed class SurveyOpeningsPerProductCounter(IApplicationDbContext db) : IUsageCounter<Product>
{
    public string Source => "survey-openings";

    public Task<int> CountAsync(Product target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Set<SurveyOpening>().CountAsync(o => o.ProductId == id, cancellationToken);
    }
}

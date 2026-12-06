using FluentValidation;
using Rawaq.Application.Features.Catalog.Products.Common;

namespace Rawaq.Application.Features.Catalog.Products.Queries.GetProducts;

internal sealed class GetProductsQueryValidator : AbstractValidator<GetProductsQuery>
{
    public GetProductsQueryValidator() =>
        RuleFor(q => q.Filter.Sort)
            .Must(sort => sort is null || ProductFilter.SortFields.Contains(sort.TrimStart('-')))
            .WithMessage("الفرز بأحد الحقول: name أو price أو type أو family (و - قبله للتنازلي).");
}

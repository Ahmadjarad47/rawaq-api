using FluentValidation;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Queries.CheckPrices;

internal sealed class CheckPricesQueryValidator : AbstractValidator<CheckPricesQuery>
{
    public CheckPricesQueryValidator()
    {
        RuleFor(q => q.Lines).Must(v => v is { Count: >= 1 and <= 100 }).WithMessage("سطر واحد على الأقل وحتى 100 سطر.");
        RuleForEach(q => q.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId).NotEmpty().WithMessage("المنتج مطلوب.");
            line.RuleFor(l => l.Qty).InclusiveBetween(Order.MinQty, Order.MaxQty).WithMessage("الكمية عدد صحيح من 1 إلى 10000.");
            line.RuleFor(l => l.Width).InclusiveBetween(1, Order.MaxSize).WithMessage("العرض من 1 إلى 1000 سم.");
            line.RuleFor(l => l.Height).InclusiveBetween(1, Order.MaxSize).WithMessage("الارتفاع من 1 إلى 1000 سم.");
        });
    }
}

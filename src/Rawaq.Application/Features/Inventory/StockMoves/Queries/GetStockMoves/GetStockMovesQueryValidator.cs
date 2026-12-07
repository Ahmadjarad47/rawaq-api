using FluentValidation;

namespace Rawaq.Application.Features.Inventory.StockMoves.Queries.GetStockMoves;

internal sealed class GetStockMovesQueryValidator : AbstractValidator<GetStockMovesQuery>
{
    public GetStockMovesQueryValidator()
    {
        RuleFor(q => q.Source)
            .Must(v => string.IsNullOrEmpty(v) || GetStockMovesQuery.Sources.Contains(v)).WithMessage("المصدر: manual أو opening أو voucher-issue أو voucher-cancel أو po-receive.");
        RuleFor(q => q)
            .Must(q => q.From is null || q.To is null || q.From <= q.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.")
            .OverridePropertyName("from");
    }
}

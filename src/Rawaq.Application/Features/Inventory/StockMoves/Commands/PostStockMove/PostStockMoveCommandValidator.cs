using FluentValidation;

namespace Rawaq.Application.Features.Inventory.StockMoves.Commands.PostStockMove;

internal sealed class PostStockMoveCommandValidator : AbstractValidator<PostStockMoveCommand>
{
    public PostStockMoveCommandValidator()
    {
        RuleFor(c => c.ItemId).NotEmpty().WithMessage("الصنف مطلوب.");
        RuleFor(c => c.Kind).NotNull().WithMessage("نوع الحركة مطلوب: in أو out أو adjust.");
        RuleFor(c => c.Qty).NotNull().WithMessage("الكمية مطلوبة.");
        RuleFor(c => c.Date).NotNull().WithMessage("تاريخ الحركة مطلوب.");
    }
}

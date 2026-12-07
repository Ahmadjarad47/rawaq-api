using FluentValidation;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.CreateStockItem;

internal sealed class CreateStockItemCommandValidator : StockItemDraftValidator<CreateStockItemCommand>
{
    public CreateStockItemCommandValidator() =>
        RuleFor(c => c.OpeningQty)
            .Must(v => v is not { } q || (q is >= 0 and <= StockItem.MaxQty && decimal.Round(q, 3) == q))
            .WithMessage("الرصيد الافتتاحي من 0 إلى 9,999,999.999 بثلاث خانات عشرية كحد أقصى.");
}

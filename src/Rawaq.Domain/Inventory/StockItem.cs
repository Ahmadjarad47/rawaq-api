using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Inventory;

/// <summary>
/// A stock item (<c>inventory.stock_items</c>, spec 07): the aggregate root of its balance. <see cref="Qty"/> is a stored balance that only a ledger move changes
/// (<see cref="Post"/>, R1 to R5): the move carries the signed delta and the balance after it, so the quantity always equals the sum of the item's deltas.
/// The rules that need the database (the category lookup, the material key being free, the protected delete, the row lock that precedes a post) are the handlers' work.
/// </summary>
public sealed class StockItem : AuditableEntity
{
    public const int NameMaxLength = 120;
    public const int UnitMaxLength = 20;
    public const int SupplierMaxLength = 120;
    public const decimal MaxQty = 9_999_999.999m;
    public const decimal MaxCost = 999_999.999m;
    public const int MaxLeadDays = 365;

    private StockItem()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>A <c>stock-category</c> lookup code.</summary>
    public string Category { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    /// <summary>The stored balance, changed only by <see cref="Post"/>.</summary>
    public decimal Qty { get; private set; }

    public decimal MinQty { get; private set; }

    /// <summary>The cost of one unit in dinars.</summary>
    public decimal Cost { get; private set; }

    public bool Active { get; private set; }

    /// <summary>Free text (there is no supplier entity), trimmed; null when empty.</summary>
    public string? Supplier { get; private set; }

    /// <summary>The ETA engine key this item stands for (see <see cref="MaterialKeys"/>), or null.</summary>
    public string? MaterialKey { get; private set; }

    /// <summary>Supply lead of this material in working days (R2, part 12); null = the default from the planning settings.</summary>
    public int? LeadDays { get; private set; }

    public string Level => StockRules.Level(Qty, MinQty);

    /// <summary>The shape of a draft (names, limits, the material key). The category and the key being free are checked against the database by the handler.</summary>
    public static Result Validate(StockItemDraft d)
    {
        if (d.Name?.Trim().Length is not (> 0 and <= NameMaxLength))
        {
            return StockItemErrors.NameInvalid;
        }

        if (string.IsNullOrWhiteSpace(d.Category) || !LookupCode.IsValid(d.Category.Trim()))
        {
            return StockItemErrors.CategoryInvalid;
        }

        if (d.Unit?.Trim().Length is not (> 0 and <= UnitMaxLength))
        {
            return StockItemErrors.UnitInvalid;
        }

        if (!IsQty(d.MinQty))
        {
            return StockItemErrors.QtyOutOfRange;
        }

        if (d.Cost < 0 || d.Cost > MaxCost || decimal.Round(d.Cost, 3) != d.Cost)
        {
            return StockItemErrors.CostInvalid;
        }

        if (d.LeadDays is < 0 or > MaxLeadDays)
        {
            return StockItemErrors.LeadDaysInvalid;
        }

        if ((d.Supplier?.Trim().Length ?? 0) > SupplierMaxLength)
        {
            return StockItemErrors.SupplierInvalid;
        }

        return d.MaterialKey is not null && !MaterialKeys.IsKnown(d.MaterialKey) ? StockItemErrors.MaterialKeyInvalid : Result.Success();
    }

    /// <summary>A new item with a balance of zero (an opening balance is a first <see cref="Post"/>).</summary>
    public static Result<StockItem> Create(StockItemDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var item = new StockItem();
        item.Assign(draft);
        return item;
    }

    /// <summary>R1: replaces the editable fields; the balance is not touched.</summary>
    public Result Update(StockItemDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Assign(draft);
        return Result.Success();
    }

    /// <summary>R10 (part 23): sets the cost of one unit (a purchase receipt); the other fields are not touched.</summary>
    public Result SetCost(decimal cost)
    {
        if (cost < 0 || cost > MaxCost || decimal.Round(cost, 3) != cost)
        {
            return StockItemErrors.CostInvalid;
        }

        Cost = cost;
        return Result.Success();
    }

    /// <summary>
    /// R2 to R4: posts a move. <c>in</c> adds <paramref name="qty"/>, <c>out</c> takes it away, <c>adjust</c> sets the balance to <paramref name="qty"/> (the move stores
    /// the difference as its delta, which may be zero for a confirmed count). An out above the balance is cut at zero when <paramref name="clamp"/> is true (a manual
    /// move, <see cref="StockPosting.Clamped"/>) and refused with <c>StockItem.Insufficient</c> otherwise (a voucher). The date may not pass tomorrow.
    /// The row must be locked by the caller (R6). Works on the stored balance, so nothing else need be loaded.
    /// </summary>
    public Result<StockPosting> Post(
        StockMoveKind kind,
        decimal qty,
        DateOnly onDate,
        DateOnly today,
        string? reference,
        string? note,
        StockMoveSource source,
        Guid? sourceId,
        DateTimeOffset at,
        Guid? by,
        bool clamp)
    {
        if (!IsQty(qty) || (kind != StockMoveKind.Adjust && qty <= 0))
        {
            return StockItemErrors.MoveQtyInvalid;
        }

        if (onDate == default || onDate > today.AddDays(1))
        {
            return StockItemErrors.MoveDateInvalid;
        }

        if ((reference?.Trim().Length ?? 0) > StockMove.RefMaxLength || (note?.Trim().Length ?? 0) > StockMove.NoteMaxLength)
        {
            return StockItemErrors.MoveTextInvalid;
        }

        var clamped = false;
        decimal delta;
        switch (kind)
        {
            case StockMoveKind.In:
                delta = qty;
                break;
            case StockMoveKind.Out:
                if (qty > Qty)
                {
                    if (!clamp)
                    {
                        return StockItemErrors.Insufficient;
                    }

                    clamped = true;
                }

                delta = -Math.Min(qty, Qty);
                break;
            default:
                delta = qty - Qty;
                break;
        }

        if (Qty + delta > MaxQty)
        {
            return StockItemErrors.BalanceTooLarge;
        }

        Qty += delta;
        return new StockPosting(new StockMove(Id, kind, qty, delta, Qty, onDate, at, reference, note, source, sourceId, by), clamped);
    }

    private static bool IsQty(decimal value) => value is >= 0 and <= MaxQty && decimal.Round(value, 3) == value;

    private void Assign(StockItemDraft d)
    {
        Name = d.Name.Trim();
        Category = d.Category.Trim();
        Unit = d.Unit.Trim();
        MinQty = d.MinQty;
        Cost = d.Cost;
        Active = d.Active;
        Supplier = string.IsNullOrWhiteSpace(d.Supplier) ? null : d.Supplier.Trim();
        MaterialKey = d.MaterialKey;
        LeadDays = d.LeadDays;
    }
}

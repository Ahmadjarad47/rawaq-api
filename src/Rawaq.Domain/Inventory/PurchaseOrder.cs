using System.Globalization;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>
/// A purchase order (<c>inventory.purchase_orders</c>, spec 07): the root of its lines. It is a draft until sent to the supplier (R15), then received (a whole receipt,
/// the handler posts one <c>in</c> move per line, R17) or cancelled; only the transitions of R14 exist. The stored <see cref="Total"/> is the sum of the lines,
/// kept by the aggregate. A change to a line is a change to the root (<see cref="Touch"/>).
/// </summary>
public sealed class PurchaseOrder : AuditableEntity
{
    public const int MaxLines = 100;
    public const int SupplierMaxLength = 120;
    public const int NotesMaxLength = 500;
    public const decimal MaxUnitCost = 999_999.999m;
    public const decimal MaxTotal = 999_999_999.999m;

    private readonly List<PoLine> _lines = [];

    private PurchaseOrder()
    {
    }

    /// <summary>The human number <c>PO-NNNN</c>.</summary>
    public string No { get; private set; } = string.Empty;

    /// <summary>Free text (there is no supplier entity); empty is allowed in a draft only.</summary>
    public string Supplier { get; private set; } = string.Empty;

    public DateOnly PoDate { get; private set; }

    public DateOnly ExpectedDate { get; private set; }

    public PurchaseOrderStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public decimal Total { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public IReadOnlyCollection<PoLine> Lines => _lines;

    /// <summary>Open means it still counts as quantity on order: a draft or a sent order (the front end <c>isOpen</c>).</summary>
    public static bool IsOpen(PurchaseOrderStatus status) => status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Sent;

    /// <summary><c>PO-{n:D4}</c>; the number grows past four digits.</summary>
    public static string FormatNo(long number) => "PO-" + number.ToString("0000", CultureInfo.InvariantCulture);

    /// <summary>The total of lines: each line to three decimals, then added.</summary>
    public static decimal TotalOf(IEnumerable<PoLineDraft> lines) =>
        lines.Sum(l => decimal.Round(l.Qty * l.UnitCost, 3, MidpointRounding.AwayFromZero));

    /// <summary>The shape of a draft: the supplier and the notes within their limits, the dates, at most 100 lines each with an item, a quantity above zero and a cost, no item twice, a total that fits.</summary>
    public static Result Validate(PurchaseOrderDraft d)
    {
        if ((d.Supplier?.Trim().Length ?? 0) > SupplierMaxLength)
        {
            return PurchaseOrderErrors.SupplierInvalid;
        }

        if (d.Date == default || d.ExpectedDate == default || d.ExpectedDate < d.Date)
        {
            return PurchaseOrderErrors.DateInvalid;
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            return PurchaseOrderErrors.NotesInvalid;
        }

        var lines = d.Lines ?? [];
        if (lines.Count > MaxLines)
        {
            return PurchaseOrderErrors.TooManyLines;
        }

        if (lines.Any(l => l.ItemId == Guid.Empty
                || l.Qty <= 0 || l.Qty > StockItem.MaxQty || decimal.Round(l.Qty, 3) != l.Qty
                || l.UnitCost < 0 || l.UnitCost > MaxUnitCost || decimal.Round(l.UnitCost, 3) != l.UnitCost))
        {
            return PurchaseOrderErrors.LineInvalid;
        }

        if (lines.Select(l => l.ItemId).Distinct().Count() != lines.Count)
        {
            return PurchaseOrderErrors.DuplicateItem;
        }

        return TotalOf(lines) > MaxTotal ? PurchaseOrderErrors.TotalTooLarge : Result.Success();
    }

    /// <summary>A new draft (R14 starts at draft).</summary>
    public static Result<PurchaseOrder> Create(string no, PurchaseOrderDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var order = new PurchaseOrder { No = no, Status = PurchaseOrderStatus.Draft };
        order.Assign(draft);
        return order;
    }

    /// <summary>R16: replaces the supplier, the dates, the notes and the lines of a draft. Needs the lines loaded.</summary>
    public Result ApplyDraft(PurchaseOrderDraft draft, DateTimeOffset at, Guid? by)
    {
        if (Status != PurchaseOrderStatus.Draft)
        {
            return PurchaseOrderErrors.NotEditable;
        }

        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Assign(draft);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>R14 and R15: draft to sent, with a supplier and at least one line. Needs the lines loaded.</summary>
    public Result Send(DateTimeOffset now)
    {
        if (Status != PurchaseOrderStatus.Draft)
        {
            return PurchaseOrderErrors.InvalidTransition;
        }

        if (string.IsNullOrWhiteSpace(Supplier))
        {
            return PurchaseOrderErrors.SupplierRequired;
        }

        if (_lines.Count == 0)
        {
            return PurchaseOrderErrors.NoLines;
        }

        Status = PurchaseOrderStatus.Sent;
        SentAt = now;
        return Result.Success();
    }

    /// <summary>R14 and R17: sent to received (the caller has posted the moves).</summary>
    public Result Receive(DateTimeOffset now)
    {
        if (Status != PurchaseOrderStatus.Sent)
        {
            return PurchaseOrderErrors.InvalidTransition;
        }

        Status = PurchaseOrderStatus.Received;
        ReceivedAt = now;
        return Result.Success();
    }

    /// <summary>R14: draft or sent to cancelled.</summary>
    public Result Cancel(DateTimeOffset now)
    {
        if (!IsOpen(Status))
        {
            return PurchaseOrderErrors.InvalidTransition;
        }

        Status = PurchaseOrderStatus.Cancelled;
        CancelledAt = now;
        return Result.Success();
    }

    /// <summary>R16: only a draft or a cancelled order is deleted.</summary>
    public Result CanDelete() =>
        Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Cancelled ? Result.Success() : PurchaseOrderErrors.NotDeletable;

    /// <summary>Marks the root as changed although only the lines moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private void Assign(PurchaseOrderDraft d)
    {
        Supplier = d.Supplier?.Trim() ?? string.Empty;
        PoDate = d.Date;
        ExpectedDate = d.ExpectedDate;
        Notes = string.IsNullOrWhiteSpace(d.Notes) ? null : d.Notes.Trim();

        // A line of an item that stays is updated in place: the key is (order, item), so remove + add of the same key would clash in the change tracker.
        var lines = d.Lines ?? [];
        _lines.RemoveAll(l => lines.All(x => x.ItemId != l.ItemId));
        var no = 0;
        foreach (var line in lines)
        {
            no++;
            if (_lines.Find(l => l.ItemId == line.ItemId) is { } existing)
            {
                existing.Set(no, line);
            }
            else
            {
                _lines.Add(new PoLine(Id, no, line));
            }
        }

        Total = TotalOf(lines);
    }
}

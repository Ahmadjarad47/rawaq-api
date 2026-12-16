using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.Sales;

/// <summary>
/// An order (<c>sales.orders</c>, spec 06): the aggregate root of its lines and payments. The root keeps the stored totals (<see cref="Total"/>,
/// <see cref="Paid"/>, <see cref="DoorCount"/>), the stage and the status, and the front end's rules decide how they move (R6 to R14). A change to a
/// line or a payment is a change to the root (<see cref="Touch"/>), so the version, the audit and the events follow the root.
/// The rules that need the database (the customer and the products exist and are active, the number, the protected delete) are the handlers' work.
/// </summary>
public sealed class Order : AuditableEntity
{
    public const int SiteMaxLength = 150;
    public const int MaxItems = 100;
    public const int MinQty = 1;
    public const int MaxQty = 10_000;
    public const int MaxSize = 1000;
    public const decimal MaxUnitPrice = 99_999.999m;
    public const decimal MaxTotal = 999_999_999.999m;
    public const int PhaseMaxLength = 60;

    private readonly List<OrderItem> _items = [];
    private readonly List<OrderPayment> _payments = [];

    private Order()
    {
    }

    /// <summary>The human number <c>ORD-YYYY-NNNNN</c> (R1).</summary>
    public string No { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public string Site { get; private set; } = string.Empty;

    public OrderStatus Status { get; private set; }

    /// <summary>0 measure, 1 production, 2 quality, 3 ready, 4 delivered, 5 installed (see <see cref="OrderStages"/>).</summary>
    public int Stage { get; private set; }

    /// <summary>The business date of the order (Kuwait), apart from the instant it was created.</summary>
    public DateOnly OrderDate { get; private set; }

    public DateOnly DueDate { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>The contract project this order is a phase of (spec 20), or null.</summary>
    public Guid? ProjectId { get; private set; }

    /// <summary>The phase or floor of the project this order delivers; never set without a project.</summary>
    public string? Phase { get; private set; }

    public decimal Total { get; private set; }

    public decimal Paid { get; private set; }

    /// <summary>The remaining amount, <c>total - paid</c> (a generated column in the database).</summary>
    public decimal Due => Total - Paid;

    public int DoorCount { get; private set; }

    /// <summary>The official invoice number <c>INV-YYYY-NNNNN</c>, null until the invoice is issued (part 13, R1). Set once, never changed.</summary>
    public string? InvoiceNo { get; private set; }

    /// <summary>The instant the invoice was issued; null exactly when <see cref="InvoiceNo"/> is null.</summary>
    public DateTimeOffset? InvoicedAt { get; private set; }

    public DateTimeOffset StageChangedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>
    /// Part 27: the secret key of the public tracking page (32 lower-case hex characters, a random v4 GUID), made with the order. Null when the office switched the link off (R19).
    /// </summary>
    public string? TrackingToken { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items;

    public IReadOnlyCollection<OrderPayment> Payments => _payments;

    /// <summary>R1: <c>ORD-{year of the order date}-{n:D5}</c>.</summary>
    public static string FormatNo(int year, long number) =>
        "ORD-" + year.ToString("0000", CultureInfo.InvariantCulture) + "-" + number.ToString("00000", CultureInfo.InvariantCulture);

    /// <summary>R2 (the shape of the draft) and the limits of R4. The customer, the products and the colours are checked against the database by the handler.</summary>
    public static Result Validate(OrderDraft d)
    {
        if (d.CustomerId == Guid.Empty)
        {
            return OrderErrors.CustomerRequired;
        }

        if (d.Site?.Trim().Length is not (> 0 and <= SiteMaxLength))
        {
            return OrderErrors.SiteInvalid;
        }

        if ((d.Notes?.Trim().Length ?? 0) > CrmRules.NotesMaxLength)
        {
            return OrderErrors.NotesInvalid;
        }

        if ((d.Phase?.Trim().Length ?? 0) > PhaseMaxLength)
        {
            return OrderErrors.PhaseInvalid;
        }

        if (!string.IsNullOrWhiteSpace(d.Phase) && d.ProjectId is null)
        {
            return OrderErrors.PhaseWithoutProject;
        }

        var items = d.Items ?? [];
        if (items.Count is < 1 or > MaxItems || items.Any(i => i.ProductId == Guid.Empty))
        {
            return OrderErrors.ItemsInvalid;
        }

        foreach (var item in items)
        {
            if (item.Qty is < MinQty or > MaxQty)
            {
                return OrderErrors.QtyInvalid;
            }

            if (item.UnitPrice < 0 || item.UnitPrice > MaxUnitPrice || decimal.Round(item.UnitPrice, 3) != item.UnitPrice)
            {
                return OrderErrors.PriceInvalid;
            }

            if (item.Width is < 1 or > MaxSize || item.Height is < 1 or > MaxSize)
            {
                return OrderErrors.SizeInvalid;
            }
        }

        return items.Sum(i => i.Qty * i.UnitPrice) > MaxTotal ? OrderErrors.TotalTooLarge : Result.Success();
    }

    /// <summary>
    /// R1 to R5: a new order, <c>pending</c> at stage 0, with the lines of the draft (their ids, if any, are ignored). <paramref name="orderDate"/> is the
    /// business date (the Kuwait today for a client, the quote's day for a seed).
    /// </summary>
    public static Result<Order> Create(string no, OrderDraft draft, DateOnly orderDate, DateTimeOffset now)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (draft.DueDate < orderDate)
        {
            return OrderErrors.DueBeforeOrderDate;
        }

        var order = new Order
        {
            No = no,
            CustomerId = draft.CustomerId,
            Site = draft.Site.Trim(),
            Status = OrderStatus.Pending,
            Stage = OrderStages.Measure,
            OrderDate = orderDate,
            DueDate = draft.DueDate,
            Notes = CrmRules.Clean(draft.Notes),
            ProjectId = draft.ProjectId,
            Phase = draft.ProjectId is null ? null : CrmRules.Clean(draft.Phase),
            StageChangedAt = now,
            TrackingToken = NewTrackingToken(),
        };

        for (var i = 0; i < draft.Items.Count; i++)
        {
            order._items.Add(new OrderItem(order.Id, i + 1, draft.Items[i]));
        }

        order.RecomputeItems();
        return order;
    }

    /// <summary>
    /// R6 to R8: the edit keeps the number, the order date, the payments, the stage and the status. A line with an id is updated (and keeps its
    /// number), a line of the order that is missing from the draft is removed, a line without an id is added with the next free number. The root is touched
    /// (<paramref name="at"/>, <paramref name="by"/>) so the version moves even when only a line changed. A cancelled order is not edited (R7), and the total may
    /// not fall under what was paid (R8). Needs the lines loaded.
    /// </summary>
    public Result ApplyDraft(OrderDraft draft, DateTimeOffset at, Guid? by)
    {
        if (Status == OrderStatus.Cancelled)
        {
            return OrderErrors.Cancelled;
        }

        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        if (draft.DueDate < OrderDate)
        {
            return OrderErrors.DueBeforeOrderDate;
        }

        var sent = draft.Items.Where(i => i.Id is not null).Select(i => i.Id!.Value).ToList();
        if (sent.Distinct().Count() != sent.Count)
        {
            return OrderErrors.ItemsInvalid;
        }

        if (sent.Any(id => _items.TrueForAll(i => i.Id != id)))
        {
            return OrderErrors.ItemNotFound;
        }

        if (draft.Items.Sum(i => i.Qty * i.UnitPrice) < Paid)
        {
            return OrderErrors.TotalBelowPaid;
        }

        var nextLine = _items.Count == 0 ? 0 : _items.Max(i => i.LineNo);
        _items.RemoveAll(i => !sent.Contains(i.Id));
        foreach (var item in draft.Items)
        {
            if (item.Id is { } id)
            {
                _items.Find(i => i.Id == id)!.Assign(item);
            }
            else
            {
                _items.Add(new OrderItem(Id, ++nextLine, item));
            }
        }

        CustomerId = draft.CustomerId;
        Site = draft.Site.Trim();
        DueDate = draft.DueDate;
        Notes = CrmRules.Clean(draft.Notes);
        ProjectId = draft.ProjectId;
        Phase = draft.ProjectId is null ? null : CrmRules.Clean(draft.Phase);
        RecomputeItems();
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>
    /// R9: moves the order to a stage. A cancelled order does not move (<c>Order.Cancelled</c>), the same stage changes nothing
    /// (<paramref name="changed"/> false). Stage 5 completes it, stage 0 turns a completed one back to pending, any stage above 0 makes it in progress;
    /// stage 0 from pending or in progress leaves the status as it is (the same as the front end <c>withStage</c>).
    /// </summary>
    public Result MoveToStage(int stage, DateTimeOffset now, out bool changed)
    {
        changed = false;
        if (!OrderStages.IsValid(stage))
        {
            return OrderErrors.StageInvalid;
        }

        if (Status == OrderStatus.Cancelled)
        {
            return OrderErrors.Cancelled;
        }

        if (stage == Stage)
        {
            return Result.Success();
        }

        Stage = stage;
        StageChangedAt = now;
        SetStatus(StatusFor(Status, stage), now);
        changed = true;
        return Result.Success();
    }

    /// <summary>R10: cancels an order that is not cancelled; the stage and the data stay.</summary>
    public Result Cancel(DateTimeOffset now)
    {
        if (Status == OrderStatus.Cancelled)
        {
            return OrderErrors.AlreadyCancelled;
        }

        SetStatus(OrderStatus.Cancelled, now);
        return Result.Success();
    }

    /// <summary>R11: re-opens a cancelled order: pending, then the status its stage gives (5 completed, above 0 in progress, 0 pending).</summary>
    public Result Reopen(DateTimeOffset now)
    {
        if (Status != OrderStatus.Cancelled)
        {
            return OrderErrors.NotCancelled;
        }

        SetStatus(StatusFor(OrderStatus.Pending, Stage), now);
        return Result.Success();
    }

    /// <summary>
    /// Part 13 R2 and R3: whether a new invoice may be issued now: a cancelled order is refused (<c>Order.Cancelled</c>), and so is one with no doors
    /// or a zero total (<c>Invoice.Empty</c>). An order that already has an invoice is not asked (R1: the handler answers with its number).
    /// </summary>
    public Result CanIssueInvoice()
    {
        if (Status == OrderStatus.Cancelled)
        {
            return OrderErrors.Cancelled;
        }

        return DoorCount <= 0 || Total <= 0 ? InvoiceErrors.Empty : Result.Success();
    }

    /// <summary>
    /// Part 13 R1 to R3: fixes the invoice number on the order, once. A second call changes nothing and succeeds (<paramref name="issued"/> false), so the
    /// caller must not take a new number for it. The root is touched so the version, the audit and the events follow.
    /// </summary>
    public Result IssueInvoice(string invoiceNo, DateTimeOffset at, Guid? by, out bool issued)
    {
        issued = false;
        if (InvoiceNo is not null)
        {
            return Result.Success();
        }

        if (CanIssueInvoice() is { IsFailure: true } refused)
        {
            return refused;
        }

        (InvoiceNo, InvoicedAt) = (invoiceNo, at);
        Touch(at, by);
        issued = true;
        return Result.Success();
    }

    /// <summary>Part 13: <c>INV-{year}-{n:D5}</c>.</summary>
    public static string FormatInvoiceNo(int year, long number) =>
        "INV-" + year.ToString("0000", CultureInfo.InvariantCulture) + "-" + number.ToString("00000", CultureInfo.InvariantCulture);

    /// <summary>
    /// R12: adds a payment (<paramref name="receiptNo"/> is the receipt number the handler took in the same transaction, part 13 R6). In this order: not cancelled, the amount above zero, the amount no more than the remaining amount (plus the rounding noise
    /// of <see cref="OrderRules.PaymentTolerance"/>), the date not after <paramref name="today"/>. The amount is rounded to three decimals
    /// (away from zero) and never above the remaining amount. Works on the stored totals: the payments need not be loaded.
    /// </summary>
    public Result<OrderPayment> AddPayment(string receiptNo, decimal amount, DateOnly paidOn, PaymentMethod method, string? note, DateOnly today, DateTimeOffset now, Guid? by)
    {
        if (Status == OrderStatus.Cancelled)
        {
            return OrderErrors.PaymentOnCancelled;
        }

        if (amount <= 0)
        {
            return OrderErrors.PaymentAmountInvalid;
        }

        if (amount > Due + OrderRules.PaymentTolerance)
        {
            return OrderErrors.PaymentExceedsDue(Due);
        }

        var rounded = Math.Min(decimal.Round(amount, 3, MidpointRounding.AwayFromZero), Due);
        if (rounded <= 0)
        {
            return OrderErrors.PaymentAmountInvalid;
        }

        if (paidOn > today)
        {
            return OrderErrors.PaymentInFuture;
        }

        if ((note?.Trim().Length ?? 0) > OrderPayment.NoteMaxLength)
        {
            return OrderErrors.PaymentNoteInvalid;
        }

        var payment = new OrderPayment(Id, receiptNo, rounded, paidOn, method, note, now, by);
        _payments.Add(payment);
        Paid += rounded;
        return payment;
    }

    /// <summary>R13: deletes one of this order's payments (also on a cancelled order, as a correction). Needs the payments loaded.</summary>
    public Result RemovePayment(Guid paymentId)
    {
        var payment = _payments.Find(p => p.Id == paymentId);
        if (payment is null)
        {
            return OrderErrors.PaymentNotFound;
        }

        _payments.Remove(payment);
        Paid = _payments.Sum(p => p.Amount);
        return Result.Success();
    }

    /// <summary>R15 (the aggregate's part): an order with payments is not deleted. Needs <see cref="Paid"/> only.</summary>
    public Result CanDelete() => Paid > 0 || _payments.Count > 0 ? OrderErrors.HasPayments : Result.Success();

    /// <summary>Part 27: a fresh tracking token (a random GUID without dashes).</summary>
    public static string NewTrackingToken() => Guid.NewGuid().ToString("N");

    /// <summary>Quote tracking: an order made from a quote keeps the quote's tracking key, so the customer's link goes on to the order. Only for an order not saved yet.</summary>
    public void AdoptTrackingToken(string token) => TrackingToken = token;

    /// <summary>Part 27 R19: a new tracking link; the old one stops at once. The root is touched so the version, the audit and the events follow.</summary>
    public void RegenerateTracking(DateTimeOffset at, Guid? by)
    {
        TrackingToken = NewTrackingToken();
        Touch(at, by);
    }

    /// <summary>Part 27 R19: switches the tracking link off (the public page and the lookup answer "not found").</summary>
    public void RevokeTracking(DateTimeOffset at, Guid? by)
    {
        TrackingToken = null;
        Touch(at, by);
    }

    /// <summary>Marks the root as changed although only child rows moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private static OrderStatus StatusFor(OrderStatus current, int stage) =>
        stage >= OrderStages.Installed ? OrderStatus.Completed
        : stage == OrderStages.Measure && current == OrderStatus.Completed ? OrderStatus.Pending
        : stage > OrderStages.Measure ? OrderStatus.InProgress
        : current;

    /// <summary>R14: sets the status and the completion and cancellation stamps that go with it.</summary>
    private void SetStatus(OrderStatus status, DateTimeOffset now)
    {
        CompletedAt = status == OrderStatus.Completed ? (Status == OrderStatus.Completed ? CompletedAt : now) : null;
        CancelledAt = status == OrderStatus.Cancelled ? (Status == OrderStatus.Cancelled ? CancelledAt : now) : null;
        Status = status;
    }

    private void RecomputeItems()
    {
        Total = _items.Sum(i => i.LineTotal);
        DoorCount = _items.Sum(i => i.Qty);
    }
}

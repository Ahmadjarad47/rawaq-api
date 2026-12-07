using System.Globalization;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>
/// An issue voucher (<c>inventory.vouchers</c>, spec 07): materials released from the stock to production, optionally for an order. The root of its lines; a change to a
/// line is a change to the root (<see cref="Touch"/>). Draft until issued (R12: no shortage allowed, then one <c>out</c> move per line), cancelled with compensating
/// moves once issued (R13). The balances and the ledger are the handlers' work (they lock the items first, R6).
/// </summary>
public sealed class Voucher : AuditableEntity
{
    public const int MaxLines = 100;
    public const int NoteMaxLength = 200;
    public const int IssuedByMaxLength = 120;

    private readonly List<VoucherLine> _lines = [];

    private Voucher()
    {
    }

    /// <summary>The human number <c>ISS-NNNN</c>.</summary>
    public string No { get; private set; } = string.Empty;

    public Guid? OrderId { get; private set; }

    public DateOnly VoucherDate { get; private set; }

    public VoucherStatus Status { get; private set; }

    public string? Note { get; private set; }

    public string? IssuedBy { get; private set; }

    public DateTimeOffset? IssuedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public IReadOnlyCollection<VoucherLine> Lines => _lines;

    /// <summary><c>ISS-{n:D4}</c>; the number grows past four digits (<c>ISS-10000</c>).</summary>
    public static string FormatNo(long number) => "ISS-" + number.ToString("0000", CultureInfo.InvariantCulture);

    /// <summary>R9: the lines with the same item added together (the first position is kept), nothing dropped. The front end <c>normalizeLines</c>.</summary>
    public static IReadOnlyList<VoucherLineDraft> Normalize(IEnumerable<VoucherLineDraft> lines) =>
        [.. lines.GroupBy(l => l.ItemId).Select(g => new VoucherLineDraft(g.Key, g.Sum(l => l.Qty)))];

    /// <summary>R9: at least one line, an item and a quantity above zero (three decimals) on each, at most 100 items; the note within 200 characters; the date given.</summary>
    public static Result Validate(VoucherDraft d)
    {
        if (d.Date == default)
        {
            return VoucherErrors.DateInvalid;
        }

        if ((d.Note?.Trim().Length ?? 0) > NoteMaxLength)
        {
            return VoucherErrors.NoteInvalid;
        }

        var lines = d.Lines ?? [];
        if (lines.Count == 0)
        {
            return VoucherErrors.NoLines;
        }

        if (lines.Any(l => l.ItemId == Guid.Empty || l.Qty <= 0 || l.Qty > StockItem.MaxQty || decimal.Round(l.Qty, 3) != l.Qty))
        {
            return VoucherErrors.LineInvalid;
        }

        return Normalize(lines).Count > MaxLines ? VoucherErrors.TooManyLines : Result.Success();
    }

    /// <summary>A new draft with the merged lines.</summary>
    public static Result<Voucher> Create(string no, VoucherDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var voucher = new Voucher { No = no, Status = VoucherStatus.Draft };
        voucher.Assign(draft);
        return voucher;
    }

    /// <summary>R11: replaces the order, the date, the note and the lines of a draft. Needs the lines loaded.</summary>
    public Result ApplyDraft(VoucherDraft draft, DateTimeOffset at, Guid? by)
    {
        if (Status != VoucherStatus.Draft)
        {
            return VoucherErrors.NotDraft;
        }

        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Assign(draft);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>
    /// R12: what the stock cannot cover. <paramref name="items"/> are the voucher's items with their locked balances. A line is short when its quantity is above the
    /// balance (an item that is missing counts as 0). Needs the lines loaded.
    /// </summary>
    public IReadOnlyList<VoucherShortage> Shortages(IReadOnlyDictionary<Guid, StockItem> items) =>
        [.. _lines.OrderBy(l => l.LineNo).Select(l =>
        {
            items.TryGetValue(l.ItemId, out var item);
            var have = item?.Qty ?? 0m;
            return new VoucherShortage(l.ItemId, item?.Name ?? string.Empty, l.Qty, have, Math.Max(l.Qty - have, 0m));
        }).Where(s => s.Missing > 0)];

    /// <summary>R12: a draft becomes issued. The caller has already posted the moves (no shortage).</summary>
    public Result Issue(string? issuedBy, DateTimeOffset now)
    {
        if (Status != VoucherStatus.Draft)
        {
            return VoucherErrors.NotDraft;
        }

        if ((issuedBy?.Trim().Length ?? 0) > IssuedByMaxLength)
        {
            return VoucherErrors.NoteInvalid;
        }

        Status = VoucherStatus.Issued;
        IssuedAt = now;
        IssuedBy = string.IsNullOrWhiteSpace(issuedBy) ? null : issuedBy.Trim();
        return Result.Success();
    }

    /// <summary>R13: cancels a draft or an issued voucher (<paramref name="wasIssued"/> tells which: the caller posts the compensating moves). A cancelled one is final.</summary>
    public Result Cancel(DateTimeOffset now, out bool wasIssued)
    {
        wasIssued = false;
        if (Status == VoucherStatus.Cancelled)
        {
            return VoucherErrors.AlreadyCancelled;
        }

        wasIssued = Status == VoucherStatus.Issued;
        Status = VoucherStatus.Cancelled;
        CancelledAt = now;
        return Result.Success();
    }

    /// <summary>R11: only a draft is deleted.</summary>
    public Result CanDelete() => Status == VoucherStatus.Draft ? Result.Success() : VoucherErrors.NotDraft;

    /// <summary>Marks the root as changed although only the lines moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private void Assign(VoucherDraft d)
    {
        OrderId = d.OrderId;
        VoucherDate = d.Date;
        Note = string.IsNullOrWhiteSpace(d.Note) ? null : d.Note.Trim();
        var merged = Normalize(d.Lines);

        // A line of an item that stays is updated in place: the key is (voucher, item), so remove + add of the same key would clash in the change tracker.
        _lines.RemoveAll(l => merged.All(m => m.ItemId != l.ItemId));
        var no = 0;
        foreach (var line in merged)
        {
            no++;
            if (_lines.Find(l => l.ItemId == line.ItemId) is { } existing)
            {
                existing.Set(no, line.Qty);
            }
            else
            {
                _lines.Add(new VoucherLine(Id, no, line.ItemId, line.Qty));
            }
        }
    }
}

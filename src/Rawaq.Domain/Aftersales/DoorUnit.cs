using System.Globalization;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Aftersales;

/// <summary>
/// One physical door (<c>aftersales.door_units</c>, spec 19): an order line of quantity 4 is four units. It has a readable <see cref="Code"/>, a secret <see cref="PublicToken"/> that is printed as a QR sticker
/// on the door frame, a warranty that starts on the install day and an optional next-maintenance date. The product, family, colour and size are a snapshot (the order may be edited later), and there is no foreign key
/// to the order line for the same reason: the line number is kept as a plain number.
/// </summary>
public sealed class DoorUnit : AuditableEntity
{
    public const int MinWarrantyMonths = 0;
    public const int MaxWarrantyMonths = 120;
    public const int MaxMaintenanceIntervalMonths = 60;
    public const int InactiveReasonMinLength = 3;
    public const int InactiveReasonMaxLength = 200;

    private DoorUnit()
    {
    }

    public Guid OrderId { get; private set; }

    /// <summary>The line number of the order at the time the unit was issued (a snapshot, no foreign key).</summary>
    public short LineNo { get; private set; }

    /// <summary>1 to the quantity of the line.</summary>
    public short UnitNo { get; private set; }

    /// <summary><c>{orderNo}-{lineNo}-{unitNo}</c>, for example <c>ORD-2026-00042-1-3</c>.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>32 lower-case hex characters (a random v4 GUID, 122 bits). It is the only key of the public page; <see cref="RotateToken"/> replaces it.</summary>
    public string PublicToken { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public string ProductNameAr { get; private set; } = string.Empty;

    public string ProductNameEn { get; private set; } = string.Empty;

    public string Family { get; private set; } = string.Empty;

    public string? Color { get; private set; }

    public short? Width { get; private set; }

    public short? Height { get; private set; }

    /// <summary>The day it was installed (Kuwait).</summary>
    public DateOnly InstalledOn { get; private set; }

    public Guid? InstalledByTeamId { get; private set; }

    public short WarrantyMonths { get; private set; }

    /// <summary><c>InstalledOn + WarrantyMonths</c>; stored, and worked out again when either changes.</summary>
    public DateOnly WarrantyEndsOn { get; private set; }

    /// <summary>The day the next maintenance reminder is due; null means the reminder is off for this door.</summary>
    public DateOnly? NextMaintenanceOn { get; private set; }

    /// <summary>How many reminders were queued.</summary>
    public short MaintenanceCycles { get; private set; }

    public bool Active { get; private set; } = true;

    /// <summary>R22: why the door was taken out of service (removed, replaced...); null while it is active. Internal: the public page never shows it.</summary>
    public string? InactiveReason { get; private set; }

    /// <summary>R22: when the door was taken out of service; null while it is active.</summary>
    public DateTimeOffset? InactiveSince { get; private set; }

    /// <summary><c>ORD-2026-00042-1-3</c>.</summary>
    public static string FormatCode(string orderNo, int lineNo, int unitNo) =>
        orderNo + "-" + lineNo.ToString(CultureInfo.InvariantCulture) + "-" + unitNo.ToString(CultureInfo.InvariantCulture);

    /// <summary>A fresh public token: a random GUID without dashes (spec 19 R17).</summary>
    public static string NewToken() => Guid.NewGuid().ToString("N");

    /// <summary>R3: <paramref name="installedOn"/> plus the warranty months.</summary>
    public static DateOnly WarrantyEnd(DateOnly installedOn, int warrantyMonths) => installedOn.AddMonths(warrantyMonths);

    /// <summary>R1 to R3: a new unit for the draft. The warranty ends and the next maintenance (when the interval is above zero) are worked out here.</summary>
    public static DoorUnit Issue(DoorUnitDraft d) => new()
    {
        OrderId = d.OrderId,
        LineNo = (short)d.LineNo,
        UnitNo = (short)d.UnitNo,
        Code = FormatCode(d.OrderNo, d.LineNo, d.UnitNo),
        PublicToken = NewToken(),
        ProductId = d.ProductId,
        ProductNameAr = d.ProductNameAr,
        ProductNameEn = d.ProductNameEn,
        Family = d.Family,
        Color = d.Color,
        Width = (short?)d.Width,
        Height = (short?)d.Height,
        InstalledOn = d.InstalledOn,
        InstalledByTeamId = d.InstalledByTeamId,
        WarrantyMonths = (short)d.WarrantyMonths,
        WarrantyEndsOn = WarrantyEnd(d.InstalledOn, d.WarrantyMonths),
        NextMaintenanceOn = d.MaintenanceIntervalMonths > 0 ? d.InstalledOn.AddMonths(d.MaintenanceIntervalMonths) : null,
        Active = true,
    };

    /// <summary>Whether the warranty still holds on <paramref name="today"/> (the end day itself counts).</summary>
    public bool WarrantyActive(DateOnly today) => today <= WarrantyEndsOn;

    /// <summary>The whole days left in the warranty (zero when it ended).</summary>
    public int WarrantyDaysLeft(DateOnly today) => Math.Max(0, WarrantyEndsOn.DayNumber - today.DayNumber);

    /// <summary>R16: the install day (not in the future), the warranty months (0 to 120) and the next maintenance (not before the install day, or null). The end of the warranty is worked out again.</summary>
    public Result Correct(DateOnly installedOn, int warrantyMonths, DateOnly? nextMaintenanceOn, DateOnly today)
    {
        var failed = new List<string>();
        if (installedOn == default || installedOn > today)
        {
            failed.Add("installedOn");
        }

        if (warrantyMonths is < MinWarrantyMonths or > MaxWarrantyMonths)
        {
            failed.Add("warrantyMonths");
        }

        if (nextMaintenanceOn is { } next && next < installedOn)
        {
            failed.Add("nextMaintenanceOn");
        }

        if (failed.Count > 0)
        {
            return DoorUnitErrors.Invalid(failed);
        }

        InstalledOn = installedOn;
        WarrantyMonths = (short)warrantyMonths;
        WarrantyEndsOn = WarrantyEnd(installedOn, warrantyMonths);
        NextMaintenanceOn = nextMaintenanceOn;
        return Result.Success();
    }

    /// <summary>
    /// R22: takes the door out of service (it was removed or replaced). The reason (3 to 200 characters) is kept; the public page then says the door is no longer active and refuses service requests, and the
    /// maintenance reminder and the sticker sheet skip it. A door that is already inactive is a conflict. The live-ticket check needs the database, so the handler does it first.
    /// </summary>
    public Result Deactivate(string? reason, DateTimeOffset now)
    {
        if (!Active)
        {
            return DoorUnitErrors.AlreadyInactive;
        }

        var text = reason?.Trim();
        if (text is null || text.Length is < InactiveReasonMinLength or > InactiveReasonMaxLength)
        {
            return DoorUnitErrors.ReasonRequired;
        }

        Active = false;
        InactiveReason = text;
        InactiveSince = now;
        return Result.Success();
    }

    /// <summary>R23: puts an inactive door back in service (taken out by mistake); the reason and the day are cleared. A door that is already active is a conflict.</summary>
    public Result Reactivate()
    {
        if (Active)
        {
            return DoorUnitErrors.AlreadyActive;
        }

        Active = true;
        InactiveReason = null;
        InactiveSince = null;
        return Result.Success();
    }

    /// <summary>R17: a new public token; the old one stops working at once (a lost sticker, or one that was misused).</summary>
    public void RotateToken() => PublicToken = NewToken();

    /// <summary>
    /// R18: after the reminder was queued, the next one is due one interval later (at least one interval; an overdue door skips the intervals already passed so it is not reminded again tomorrow)
    /// and the cycle count goes up.
    /// </summary>
    public void AdvanceMaintenance(DateOnly day, int intervalMonths)
    {
        var next = NextMaintenanceOn ?? day;
        do
        {
            next = next.AddMonths(intervalMonths);
        }
        while (next <= day);

        NextMaintenanceOn = next;
        MaintenanceCycles++;
    }
}

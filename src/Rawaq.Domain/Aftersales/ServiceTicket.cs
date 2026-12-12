using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Domain.Aftersales;

/// <summary>
/// A service (maintenance) request for an order or one door of it (<c>aftersales.service_tickets</c>, spec 19): open, then scheduled (a date, a half of the day and a team), then done, closed or cancelled.
/// It carries the in-warranty flag worked out when it was made (R9) and, for a paid visit, an amount that is only recorded (no invoice).
/// </summary>
public sealed class ServiceTicket : AuditableEntity
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 80;
    public const int DescriptionMinLength = 10;
    public const int DescriptionMaxLength = 1000;
    public const int NoteMinLength = 3;
    public const int NoteMaxLength = 500;
    public const decimal MaxCharge = 999_999_999.999m;

    private ServiceTicket()
    {
    }

    /// <summary>The human number <c>SRV-YYYY-NNNNN</c> (the <c>service</c> counter, yearly).</summary>
    public string No { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    /// <summary>The door; null for a staff ticket on the whole order.</summary>
    public Guid? DoorUnitId { get; private set; }

    public TicketSource Source { get; private set; }

    public string ContactName { get; private set; } = string.Empty;

    public string ContactPhone { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public ServiceTicketStatus Status { get; private set; }

    public DateOnly? VisitDate { get; private set; }

    public JobWindow? VisitWindow { get; private set; }

    public Guid? TeamId { get; private set; }

    public bool InWarranty { get; private set; }

    /// <summary>The amount of a paid visit (recorded only). Always null or zero while <see cref="InWarranty"/>.</summary>
    public decimal? ChargeAmount { get; private set; }

    /// <summary>What was done (for a done ticket) or why it was closed (R13).</summary>
    public string? ResolutionNote { get; private set; }

    /// <summary>An internal note (the customer's repeated requests are added here, R8).</summary>
    public string? StaffNote { get; private set; }

    public DateTimeOffset? DoneAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary><c>SRV-{year}-{n:D5}</c>.</summary>
    public static string FormatNo(int year, long number) =>
        "SRV-" + year.ToString("0000", CultureInfo.InvariantCulture) + "-" + number.ToString("00000", CultureInfo.InvariantCulture);

    /// <summary>R7: the contact name (2 to 80), the phone (the customer phone rules) and the description (10 to 1000). Returns <c>ServiceTicket.Invalid</c> with the rules that failed.</summary>
    public static Result Validate(string? contactName, string? contactPhone, string? description)
    {
        var failed = new List<string>();
        if (contactName?.Trim().Length is not (>= NameMinLength and <= NameMaxLength))
        {
            failed.Add("name");
        }

        if (!CrmRules.IsPhone(contactPhone))
        {
            failed.Add("phone");
        }

        if (description?.Trim().Length is not (>= DescriptionMinLength and <= DescriptionMaxLength))
        {
            failed.Add("description");
        }

        return failed.Count == 0 ? Result.Success() : ServiceTicketErrors.Invalid(failed);
    }

    /// <summary>A new open ticket (R7). <paramref name="inWarranty"/> was worked out by the handler (R9).</summary>
    public static Result<ServiceTicket> Create(
        string no, TicketSource source, Guid orderId, Guid? doorUnitId, string? contactName, string? contactPhone, string? description, bool inWarranty)
    {
        if (Validate(contactName, contactPhone, description) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        return new ServiceTicket
        {
            No = no,
            Source = source,
            OrderId = orderId,
            DoorUnitId = doorUnitId,
            ContactName = contactName!.Trim(),
            ContactPhone = contactPhone!.Trim(),
            Description = description!.Trim(),
            Status = ServiceTicketStatus.Open,
            InWarranty = inWarranty,
        };
    }

    /// <summary>The ticket is open or scheduled.</summary>
    public bool IsLive => ServiceTicketRules.IsLive(Status);

    /// <summary>R7, R10: the contact, the description, the warranty flag, the amount and the staff note of a ticket that is not final.</summary>
    public Result Update(string? contactName, string? contactPhone, string? description, bool inWarranty, decimal? chargeAmount, string? staffNote)
    {
        if (!IsLive)
        {
            return ServiceTicketErrors.NotEditable;
        }

        if (Validate(contactName, contactPhone, description) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        if (CheckCharge(inWarranty, chargeAmount) is { IsFailure: true } charge)
        {
            return charge;
        }

        if ((staffNote?.Trim().Length ?? 0) > NoteMaxLength)
        {
            return ServiceTicketErrors.Invalid(["staffNote"]);
        }

        ContactName = contactName!.Trim();
        ContactPhone = contactPhone!.Trim();
        Description = description!.Trim();
        InWarranty = inWarranty;
        ChargeAmount = chargeAmount;
        StaffNote = CrmRules.Clean(staffNote);
        return Result.Success();
    }

    /// <summary>
    /// R11 and R12: open or scheduled goes to scheduled with a date (not before <paramref name="today"/>, a working day of <paramref name="calendar"/>), a half of the day and a team.
    /// The team must exist and be active: the handler checks it, this only checks it was named.
    /// </summary>
    public Result Schedule(DateOnly visitDate, JobWindow window, Guid teamId, DateOnly today, WorkCalendar calendar)
    {
        if (!ServiceTicketRules.CanTransition(Status, ServiceTicketStatus.Scheduled))
        {
            return ServiceTicketErrors.InvalidTransition;
        }

        var failed = new List<string>();
        if (visitDate == default || visitDate < today || !calendar.IsWorkDay(visitDate))
        {
            failed.Add("visitDate");
        }

        if (teamId == Guid.Empty)
        {
            failed.Add("teamId");
        }

        if (failed.Count > 0)
        {
            return ServiceTicketErrors.ScheduleInvalid(failed);
        }

        VisitDate = visitDate;
        VisitWindow = window;
        TeamId = teamId;
        Status = ServiceTicketStatus.Scheduled;
        return Result.Success();
    }

    /// <summary>
    /// R11, R13, R10: <c>open</c> (calls the visit off), <c>done</c>, <c>closed</c> or <c>cancelled</c>. Done and closed need a resolution note (3 to 500); the amount of a paid visit may come with them.
    /// The visit date, window and team are kept on a final ticket (the history of what was planned) and cleared when it goes back to open.
    /// </summary>
    public Result ChangeStatus(ServiceTicketStatus target, string? resolutionNote, decimal? chargeAmount, DateTimeOffset now)
    {
        if (target == ServiceTicketStatus.Scheduled || !ServiceTicketRules.CanTransition(Status, target))
        {
            return ServiceTicketErrors.InvalidTransition;
        }

        var note = CrmRules.Clean(resolutionNote);
        if (target is ServiceTicketStatus.Done or ServiceTicketStatus.Closed && note?.Length is not (>= NoteMinLength and <= NoteMaxLength))
        {
            return ServiceTicketErrors.ResolutionRequired;
        }

        if (note is { Length: > NoteMaxLength })
        {
            return ServiceTicketErrors.ResolutionRequired;
        }

        if (chargeAmount is not null && CheckCharge(InWarranty, chargeAmount) is { IsFailure: true } charge)
        {
            return charge;
        }

        switch (target)
        {
            case ServiceTicketStatus.Open:
                VisitDate = null;
                VisitWindow = null;
                TeamId = null;
                break;
            case ServiceTicketStatus.Done:
                DoneAt = now;
                ResolutionNote = note;
                break;
            case ServiceTicketStatus.Closed:
                ClosedAt = now;
                ResolutionNote = note;
                break;
            default:
                ClosedAt = now;
                ResolutionNote = note ?? ResolutionNote;
                break;
        }

        if (chargeAmount is not null)
        {
            ChargeAmount = chargeAmount;
        }

        Status = target;
        return Result.Success();
    }

    /// <summary>R8: adds the customer's repeated request to the staff note, with the date. The note keeps its newest 500 characters.</summary>
    public void AppendNote(string text, DateOnly today)
    {
        var line = $"[{today:yyyy-MM-dd}] {text.Trim()}";
        var combined = string.IsNullOrWhiteSpace(StaffNote) ? line : StaffNote + "\n" + line;
        StaffNote = combined.Length > NoteMaxLength ? combined[^NoteMaxLength..] : combined;
    }

    /// <summary>R15: only a ticket that is open, or cancelled with no visit, is deleted.</summary>
    public Result CanDelete() => Status is ServiceTicketStatus.Open or ServiceTicketStatus.Cancelled && VisitDate is null ? Result.Success() : ServiceTicketErrors.NotDeletable;

    /// <summary>R10: an amount above zero only on a paid (not in-warranty) ticket, never negative, three decimals at most.</summary>
    public static Result CheckCharge(bool inWarranty, decimal? chargeAmount)
    {
        if (chargeAmount is not { } amount)
        {
            return Result.Success();
        }

        if (amount < 0 || amount > MaxCharge || decimal.Round(amount, 3) != amount)
        {
            return ServiceTicketErrors.ChargeInvalid;
        }

        return amount > 0 && inWarranty ? ServiceTicketErrors.ChargeInWarranty : Result.Success();
    }
}

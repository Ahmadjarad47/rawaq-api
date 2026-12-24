using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.Sales;

/// <summary>
/// A quote request (<c>sales.quotes</c>) from the public site, priced by the server (spec 05). The lines are an immutable snapshot (R17).
/// <see cref="OrderId"/> is set only by the conversion to an order (built with part 06); the database checks that
/// <c>status = converted</c> and <c>order_id IS NOT NULL</c> always go together.
/// </summary>
public sealed class Quote : AuditableEntity
{
    public const int NameMaxLength = 120;
    public const int CityMaxLength = 80;
    public const int MinPhoneDigits = 8;
    public const int MaxLines = 10;
    public const int MinQty = 1;
    public const int MaxQty = 500;
    public const int NoteMaxLength = 300;
    public const int MaxFollowUpAheadDays = 90;
    public const int MaxValidityDays = 180;

    private readonly List<QuoteLine> _lines = [];

    private Quote()
    {
    }

    /// <summary>The human number <c>Q-NNNN</c> (R10).</summary>
    public string No { get; private set; } = string.Empty;

    public string CustomerName { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public string? City { get; private set; }

    public string? Notes { get; private set; }

    public QuoteSource Source { get; private set; }

    public QuoteStatus Status { get; private set; }

    /// <summary>The delivery date the browser's estimate promised (informational, R11).</summary>
    public DateOnly? Eta { get; private set; }

    public decimal Total { get; private set; }

    public int DoorCount { get; private set; }

    public Guid? OrderId { get; private set; }

    /// <summary>
    /// Quote tracking (part 27 addendum): the secret key of the public tracking page from the moment the request is sent (32 lower-case hex characters). The order made from the quote takes the same key,
    /// so the link the customer already has goes on to the order.
    /// </summary>
    public string? TrackingToken { get; private set; }

    /// <summary>The site survey this quote came from (spec 21 R14), null for every other source.</summary>
    public Guid? SurveyId { get; private set; }

    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>Spec 22: the last day the offer holds (Kuwait date). An open quote past it is shown as expired; nothing changes by itself (R1).</summary>
    public DateOnly ValidUntil { get; private set; }

    /// <summary>Spec 22: the day sales should get back to the customer; only an open quote has one.</summary>
    public DateOnly? FollowUpAt { get; private set; }

    public DateTimeOffset? LastContactAt { get; private set; }

    /// <summary>The <c>lost-reason</c> lookup code of a lost quote (null for an old one that was lost before part 22).</summary>
    public string? LostReason { get; private set; }

    public string? LostNote { get; private set; }

    public short RemindersSent { get; private set; }

    public IReadOnlyCollection<QuoteLine> Lines => _lines;

    /// <summary>New or contacted: the quote is still being worked.</summary>
    public bool IsOpen => Status is QuoteStatus.New or QuoteStatus.Contacted;

    /// <summary>A message from the contact page: a question, not an offer. It has no doors and no price, so it never expires and there is nothing to remind about.</summary>
    public bool IsInquiry => Source == QuoteSource.Contact;

    /// <summary>Spec 22 section 2: an open quote whose last day has passed (derived, never stored). A contact message has no last day.</summary>
    public bool IsExpired(DateOnly today) => IsOpen && !IsInquiry && ValidUntil < today;

    /// <summary>The human number for a counter value: at least four digits, more after 9999 (R10).</summary>
    public static string FormatNo(long number) => "Q-" + number.ToString("0000", CultureInfo.InvariantCulture);

    /// <summary>R1 and R2 (the field shapes and the lines per source). Prices and references are the handler's work.</summary>
    public static Result Validate(QuoteDraft d, int lineCount)
    {
        if (d.CustomerName?.Trim().Length is not (> 0 and <= NameMaxLength)
            || !CrmRules.IsPhone(d.Phone, MinPhoneDigits)
            || (!string.IsNullOrWhiteSpace(d.Email) && !CrmRules.IsEmail(d.Email))
            || (d.City?.Trim().Length ?? 0) > CityMaxLength
            || (d.Notes?.Trim().Length ?? 0) > CrmRules.NotesMaxLength)
        {
            return QuoteErrors.CustomerInvalid;
        }

        return d.Source switch
        {
            QuoteSource.Contact when lineCount == 0 && !string.IsNullOrWhiteSpace(d.Notes) => Result.Success(),
            QuoteSource.Configurator or QuoteSource.Survey when lineCount is >= 1 and <= MaxLines => Result.Success(),
            _ => QuoteErrors.LinesForSource,
        };
    }

    /// <summary>
    /// Builds a new quote (status <c>new</c>, or <c>contacted</c> for one made from a site survey: the customer is already in touch, spec 21 R14) with its priced lines; the total and the door count come from
    /// the lines (R9). <paramref name="surveyId"/> links a survey quote to its survey. <paramref name="schedule"/> is the validity and the first follow-up day (spec 22 R1);
    /// without one the defaults of the settings (14 and 2 days from the Kuwait day of <paramref name="now"/>) apply.
    /// </summary>
    public static Result<Quote> Create(string no, QuoteDraft draft, IReadOnlyList<QuoteLineDraft> lines, DateTimeOffset now, Guid? surveyId = null, QuoteSchedule? schedule = null)
    {
        var valid = Validate(draft, lines.Count);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var quote = new Quote
        {
            No = no,
            CustomerName = draft.CustomerName.Trim(),
            Phone = draft.Phone.Trim(),
            Email = CrmRules.Clean(draft.Email),
            City = CrmRules.Clean(draft.City),
            Notes = CrmRules.Clean(draft.Notes),
            Source = draft.Source,
            Status = draft.Source == QuoteSource.Survey ? QuoteStatus.Contacted : QuoteStatus.New,
            SurveyId = surveyId,
            Eta = draft.Eta,
            StatusChangedAt = now,
            // A contact message is a question, not an order: there is nothing to follow.
            TrackingToken = draft.Source == QuoteSource.Contact ? null : Order.NewTrackingToken(),
        };
        var plan = schedule ?? QuoteSchedule.Default(now);
        quote.ValidUntil = plan.ValidUntil;
        quote.FollowUpAt = plan.FollowUpAt;

        for (var i = 0; i < lines.Count; i++)
        {
            quote._lines.Add(new QuoteLine(quote.Id, i + 1, lines[i]));
        }

        quote.Total = quote._lines.Sum(l => l.LineTotal);
        quote.DoorCount = quote._lines.Sum(l => l.Qty);
        return quote;
    }

    /// <summary>Keeps the e-mail the customer gives on the tracking page when the request has none; an existing one is never replaced.</summary>
    public bool FillEmail(string? email)
    {
        if (Email is not null || CrmRules.Clean(email) is not { } given || !CrmRules.IsEmail(given))
        {
            return false;
        }

        Email = given;
        return true;
    }

    /// <summary>
    /// R13: the manual transitions <c>new → contacted</c>, <c>new → lost</c>, <c>contacted → lost</c> and <c>lost → contacted</c> (re-open).
    /// The same status changes nothing. <c>converted</c> is never set by hand (<c>Quote.UseConvert</c>) and never left (<c>Quote.InvalidTransition</c>).
    /// Spec 22: <c>lost</c> needs a reason (R5, <c>Quote.LostReasonRequired</c>; the handler checks the code against the lookup) and clears the follow-up; a re-open clears the reason and
    /// sets a new follow-up (R6); <c>contacted</c> from <c>new</c> counts as a contact (R7). <paramref name="changed"/> says whether the status moved.
    /// </summary>
    public Result ChangeStatus(QuoteStatus target, QuoteStatusChange change, out bool changed)
    {
        changed = false;
        if (target == QuoteStatus.Converted)
        {
            return QuoteErrors.UseConvert;
        }

        if (target == Status)
        {
            return Result.Success();
        }

        var allowed = (Status, target) is (QuoteStatus.New, QuoteStatus.Contacted) or (QuoteStatus.New, QuoteStatus.Lost)
            or (QuoteStatus.Contacted, QuoteStatus.Lost) or (QuoteStatus.Lost, QuoteStatus.Contacted);
        if (!allowed)
        {
            return QuoteErrors.InvalidTransition;
        }

        var previous = Status;
        if (target == QuoteStatus.Lost)
        {
            if (string.IsNullOrWhiteSpace(change.LostReason))
            {
                return QuoteErrors.LostReasonRequired;
            }

            if ((change.LostNote?.Trim().Length ?? 0) > NoteMaxLength)
            {
                return QuoteErrors.FollowUpInvalid(["lostNote"]);
            }

            LostReason = change.LostReason.Trim();
            LostNote = string.IsNullOrWhiteSpace(change.LostNote) ? null : change.LostNote.Trim();
            FollowUpAt = null;
        }
        else
        {
            LostReason = null;
            LostNote = null;
            FollowUpAt = change.Today.AddDays(change.FollowUpDays);
            if (previous == QuoteStatus.New)
            {
                LastContactAt = change.Now;
            }
        }

        Status = target;
        StatusChangedAt = change.Now;
        changed = true;
        return Result.Success();
    }

    /// <summary>
    /// R2 and R3: a contact with the customer on an open quote: <c>last_contact_at</c> is now, the next follow-up is <paramref name="nextFollowUp"/> (today to today + 90) or
    /// today plus the default days, and a <c>new</c> quote becomes <c>contacted</c>. <paramref name="note"/> is at most 300 characters.
    /// </summary>
    public Result LogContact(DateTimeOffset now, DateOnly today, int followUpDays, DateOnly? nextFollowUp, string? note)
    {
        if (!IsOpen)
        {
            return QuoteErrors.Closed;
        }

        var failed = new List<string>();
        if (nextFollowUp is { } next && (next < today || next > today.AddDays(MaxFollowUpAheadDays)))
        {
            failed.Add("nextFollowUp");
        }

        if ((note?.Trim().Length ?? 0) > NoteMaxLength)
        {
            failed.Add("note");
        }

        if (failed.Count > 0)
        {
            return QuoteErrors.FollowUpInvalid(failed);
        }

        LastContactAt = now;
        FollowUpAt = nextFollowUp ?? today.AddDays(followUpDays);
        if (Status == QuoteStatus.New)
        {
            Status = QuoteStatus.Contacted;
            StatusChangedAt = now;
        }

        return Result.Success();
    }

    /// <summary>
    /// R4: changes the follow-up day and/or the validity of an open quote. <paramref name="followUpAt"/> is today to today + 90 (or null: no follow-up); <paramref name="validUntil"/> is
    /// from the creation day (<paramref name="createdDay"/>) to 180 days after it (extending an expired quote is allowed). A field that is not <c>set</c> is left alone.
    /// </summary>
    public Result UpdateFollowUp(DateOnly today, DateOnly createdDay, bool followUpSet, DateOnly? followUpAt, bool validUntilSet, DateOnly? validUntil)
    {
        if (!IsOpen)
        {
            return QuoteErrors.Closed;
        }

        var failed = new List<string>();
        if (followUpSet && followUpAt is { } day && (day < today || day > today.AddDays(MaxFollowUpAheadDays)))
        {
            failed.Add("followUpAt");
        }

        if (validUntilSet && (validUntil is not { } until || until < createdDay || until > createdDay.AddDays(MaxValidityDays)))
        {
            failed.Add("validUntil");
        }

        if (failed.Count > 0)
        {
            return QuoteErrors.FollowUpInvalid(failed);
        }

        if (followUpSet)
        {
            FollowUpAt = followUpAt;
        }

        if (validUntilSet)
        {
            ValidUntil = validUntil!.Value;
        }

        return Result.Success();
    }

    /// <summary>R9: whether one more reminder may go: the quote must be open and below <paramref name="max"/> reminders (<c>Quote.Closed</c>, <c>Quote.ReminderLimit</c>). A contact message is refused: it has no price to remind about (<c>Quote.InquiryReminder</c>).</summary>
    public Result CheckCanRemind(int max) =>
        !IsOpen ? QuoteErrors.Closed : IsInquiry ? QuoteErrors.InquiryReminder : RemindersSent >= max ? QuoteErrors.ReminderLimit : Result.Success();

    /// <summary>R9: records a reminder that was queued. It counts as a contact (<c>last_contact_at</c>) but leaves the follow-up day alone.</summary>
    public void RecordReminder(DateTimeOffset now)
    {
        RemindersSent++;
        LastContactAt = now;
    }

    /// <summary>R16: only a <c>new</c> or <c>lost</c> quote that was never converted may be deleted (spam).</summary>
    public Result CanDelete() =>
        Status is QuoteStatus.New or QuoteStatus.Lost && OrderId is null ? Result.Success() : QuoteErrors.CannotDelete;

    /// <summary>
    /// R14: turns the quote into <c>converted</c> with the order it became (spec 05 section 4.1, step 4). Allowed from new, contacted and lost, and only for a
    /// quote with lines. Needs the lines loaded.
    /// </summary>
    public Result Convert(Guid orderId, DateTimeOffset now)
    {
        if (Status == QuoteStatus.Converted)
        {
            return QuoteErrors.AlreadyConverted;
        }

        if (_lines.Count == 0)
        {
            return QuoteErrors.NoLines;
        }

        OrderId = orderId;
        FollowUpAt = null;
        LostReason = null;
        LostNote = null;
        Status = QuoteStatus.Converted;
        StatusChangedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Spec 06 R15: the order this quote became was deleted, so the quote goes back to <c>contacted</c> with no order (the database check keeps
    /// <c>converted</c> and the order together). The quote takes the order's tracking key as it is now (<paramref name="orderTrackingToken"/>):
    /// a link the office regenerated or switched off on the order stays dead instead of coming back with the quote.
    /// </summary>
    public void ReleaseOrder(DateTimeOffset now, string? orderTrackingToken)
    {
        TrackingToken = orderTrackingToken;
        OrderId = null;
        FollowUpAt = null;
        Status = QuoteStatus.Contacted;
        StatusChangedAt = now;
    }
}

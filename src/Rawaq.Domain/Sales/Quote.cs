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

    /// <summary>The site survey this quote came from (spec 21 R14), null for every other source.</summary>
    public Guid? SurveyId { get; private set; }

    public DateTimeOffset StatusChangedAt { get; private set; }

    public IReadOnlyCollection<QuoteLine> Lines => _lines;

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
    /// the lines (R9). <paramref name="surveyId"/> links a survey quote to its survey.
    /// </summary>
    public static Result<Quote> Create(string no, QuoteDraft draft, IReadOnlyList<QuoteLineDraft> lines, DateTimeOffset now, Guid? surveyId = null)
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
        };

        for (var i = 0; i < lines.Count; i++)
        {
            quote._lines.Add(new QuoteLine(quote.Id, i + 1, lines[i]));
        }

        quote.Total = quote._lines.Sum(l => l.LineTotal);
        quote.DoorCount = quote._lines.Sum(l => l.Qty);
        return quote;
    }

    /// <summary>
    /// R13: the manual transitions <c>new → contacted</c>, <c>new → lost</c>, <c>contacted → lost</c> and <c>lost → contacted</c> (re-open).
    /// The same status changes nothing. <c>converted</c> is never set by hand (<c>Quote.UseConvert</c>) and never left (<c>Quote.InvalidTransition</c>).
    /// <paramref name="changed"/> says whether the status moved.
    /// </summary>
    public Result ChangeStatus(QuoteStatus target, DateTimeOffset now, out bool changed)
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

        Status = target;
        StatusChangedAt = now;
        changed = true;
        return Result.Success();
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
        Status = QuoteStatus.Converted;
        StatusChangedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Spec 06 R15: the order this quote became was deleted, so the quote goes back to <c>contacted</c> with no order (the database check keeps
    /// <c>converted</c> and the order together).
    /// </summary>
    public void ReleaseOrder(DateTimeOffset now)
    {
        OrderId = null;
        Status = QuoteStatus.Contacted;
        StatusChangedAt = now;
    }
}

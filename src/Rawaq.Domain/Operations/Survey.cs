using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A site survey (<c>operations.surveys</c>, spec 21): one field visit with the openings measured in it. It is a draft while the surveyor fills it in (R7), submitted when the office can
/// use it (R8), then converted into one or more quotes (R10 to R15) or cancelled (R16). A change to an opening is a change to the root (<see cref="Touch"/>), so its ETag, audit and events move.
/// </summary>
public sealed class Survey : AuditableEntity
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 120;
    public const int MinPhoneDigits = 8;
    public const int AddressMinLength = 2;
    public const int AddressMaxLength = 200;
    public const int CityMaxLength = 80;
    public const int SurveyorMaxLength = 80;
    public const int NotesMaxLength = 500;
    public const int MaxOpenings = 100;
    public const int VisitWindowDays = 365;

    private readonly List<SurveyOpening> _openings = [];

    private Survey()
    {
    }

    /// <summary>The id a device gave the survey so a retry does not make a copy (R4).</summary>
    public Guid? ClientId { get; private set; }

    /// <summary>The human number <c>SRV-YYYY-NNNNN</c>.</summary>
    public string No { get; private set; } = string.Empty;

    public Guid? CustomerId { get; private set; }

    /// <summary>The site-request quote the survey was asked for (optional, R2). It never changes.</summary>
    public Guid? QuoteId { get; private set; }

    public string ContactName { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string? City { get; private set; }

    public DateOnly VisitDate { get; private set; }

    public Guid? TeamId { get; private set; }

    /// <summary>The surveyor's name (a team member is a plain name, spec 08).</summary>
    public string? Surveyor { get; private set; }

    public SurveyStatus Status { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ConvertedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<SurveyOpening> Openings => _openings;

    /// <summary><c>SRV-{year}-{n:D5}</c>.</summary>
    public static string FormatNo(int year, long number) =>
        "SRV-" + year.ToString("0000", CultureInfo.InvariantCulture) + "-" + number.ToString("00000", CultureInfo.InvariantCulture);

    /// <summary>R1: the header fields. <paramref name="today"/> is the Kuwait business date. Returns <c>Survey.Invalid</c> with the names of the rules that failed.</summary>
    public static Result Validate(SurveyDraft d, DateOnly today)
    {
        var failed = new List<string>();
        if (d.ContactName?.Trim().Length is not (>= NameMinLength and <= NameMaxLength))
        {
            failed.Add("name");
        }

        if (!CrmRules.IsPhone(d.Phone, MinPhoneDigits))
        {
            failed.Add("phone");
        }

        if (d.Address?.Trim().Length is not (>= AddressMinLength and <= AddressMaxLength))
        {
            failed.Add("address");
        }

        if ((d.City?.Trim().Length ?? 0) > CityMaxLength)
        {
            failed.Add("city");
        }

        if ((d.Surveyor?.Trim().Length ?? 0) > SurveyorMaxLength)
        {
            failed.Add("surveyor");
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            failed.Add("notes");
        }

        if (d.VisitDate == default || d.VisitDate < today.AddDays(-VisitWindowDays) || d.VisitDate > today.AddDays(VisitWindowDays))
        {
            failed.Add("visitDate");
        }

        return failed.Count == 0 ? Result.Success() : SurveyErrors.Invalid(failed);
    }

    /// <summary>R5: at most 100 openings, each with a valid shape, no client id twice. Returns the 1-based positions that are wrong (empty when all is well).</summary>
    public static IReadOnlyList<int> InvalidOpenings(IReadOnlyList<SurveyOpeningDraft> openings)
    {
        var bad = new List<int>();
        var seen = new HashSet<Guid>();
        for (var i = 0; i < openings.Count; i++)
        {
            var clientId = openings[i].ClientId;
            if (!SurveyOpening.IsValid(openings[i]) || (clientId is { } id && !seen.Add(id)))
            {
                bad.Add(i + 1);
            }
        }

        return bad;
    }

    /// <summary>A new draft with its openings (R1, R5). The customer, quote, team, products and colours are the handler's checks.</summary>
    public static Result<Survey> Create(string no, SurveyDraft draft, IReadOnlyList<SurveyOpeningDraft> openings, DateOnly today)
    {
        if (Validate(draft, today) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (CheckOpenings(openings) is { IsFailure: true } badOpenings)
        {
            return badOpenings.Error;
        }

        var survey = new Survey { No = no, ClientId = draft.ClientId, Status = SurveyStatus.Draft };
        survey.AssignHeader(draft);
        for (var i = 0; i < openings.Count; i++)
        {
            survey._openings.Add(new SurveyOpening(survey.Id, i + 1, openings[i]));
        }

        return survey;
    }

    /// <summary>R7: replaces the header and the openings of a draft; an opening whose client id matches an existing one is updated in place, the missing ones are removed, the new ones added. Needs the openings loaded.</summary>
    public Result Replace(SurveyDraft draft, IReadOnlyList<SurveyOpeningDraft> openings, DateOnly today, DateTimeOffset at, Guid? by)
    {
        if (Status != SurveyStatus.Draft)
        {
            return SurveyErrors.NotEditable;
        }

        if (Validate(draft, today) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        if (CheckOpenings(openings) is { IsFailure: true } badOpenings)
        {
            return badOpenings;
        }

        AssignHeader(draft);

        // An existing opening is kept (and updated) when the request names its client id; every other one goes, and the new ones are added after.
        var wanted = openings.Where(o => o.ClientId is not null).Select(o => o.ClientId!.Value).ToHashSet();
        _openings.RemoveAll(o => o.ClientId is not { } id || !wanted.Contains(id));
        for (var i = 0; i < openings.Count; i++)
        {
            var d = openings[i];
            if (d.ClientId is { } clientId && _openings.Find(o => o.ClientId == clientId) is { } existing)
            {
                existing.Assign(i + 1, d);
            }
            else
            {
                _openings.Add(new SurveyOpening(Id, i + 1, d));
            }
        }

        Touch(at, by);
        return Result.Success();
    }

    /// <summary>R8: draft to submitted, with at least one opening and every opening inside the size limits. Needs the openings loaded.</summary>
    public Result Submit(SizeLimits limits, DateTimeOffset now)
    {
        if (Status != SurveyStatus.Draft)
        {
            return SurveyErrors.NotDraft;
        }

        if (_openings.Count == 0)
        {
            return SurveyErrors.NoOpenings;
        }

        var outside = _openings.Where(o => o.IsOutOfRange(limits)).Select(o => (int)o.Position).Order().ToList();
        if (outside.Count > 0)
        {
            return SurveyErrors.SizeOutOfRange(outside);
        }

        Status = SurveyStatus.Submitted;
        SubmittedAt = now;
        return Result.Success();
    }

    /// <summary>R9: submitted back to draft (before the conversion).</summary>
    public Result Reopen()
    {
        if (Status != SurveyStatus.Submitted)
        {
            return SurveyErrors.NotSubmitted;
        }

        Status = SurveyStatus.Draft;
        SubmittedAt = null;
        return Result.Success();
    }

    /// <summary>R15 and R10: the survey can be converted (it is submitted; a converted one is <c>Survey.AlreadyConverted</c>).</summary>
    public Result CanConvert() => Status switch
    {
        SurveyStatus.Submitted => Result.Success(),
        SurveyStatus.Converted => SurveyErrors.AlreadyConverted,
        _ => SurveyErrors.NotSubmitted,
    };

    /// <summary>R10: the positions of the openings that have no active product or no colour. <paramref name="activeProducts"/> is the set of active product ids.</summary>
    public IReadOnlyList<int> IncompleteOpenings(IReadOnlySet<Guid> activeProducts) =>
        [.. _openings.Where(o => o.ProductId is not { } p || !activeProducts.Contains(p) || string.IsNullOrWhiteSpace(o.Color)).Select(o => (int)o.Position).Order()];

    /// <summary>R14: submitted to converted.</summary>
    public Result MarkConverted(DateTimeOffset now)
    {
        if (CanConvert() is { IsFailure: true } refused)
        {
            return refused;
        }

        Status = SurveyStatus.Converted;
        ConvertedAt = now;
        return Result.Success();
    }

    /// <summary>R16: a draft or a submitted survey is cancelled.</summary>
    public Result Cancel(DateTimeOffset now)
    {
        if (Status is not (SurveyStatus.Draft or SurveyStatus.Submitted))
        {
            return SurveyErrors.NotCancellable;
        }

        Status = SurveyStatus.Cancelled;
        CancelledAt = now;
        return Result.Success();
    }

    /// <summary>R17: only a draft or a cancelled survey is deleted.</summary>
    public Result CanDelete() => Status is SurveyStatus.Draft or SurveyStatus.Cancelled ? Result.Success() : SurveyErrors.NotDeletable;

    /// <summary>Marks the survey as changed although only openings moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private static Result CheckOpenings(IReadOnlyList<SurveyOpeningDraft> openings)
    {
        if (openings.Count > MaxOpenings)
        {
            return SurveyErrors.OpeningInvalid([.. Enumerable.Range(MaxOpenings + 1, openings.Count - MaxOpenings)]);
        }

        return InvalidOpenings(openings) is { Count: > 0 } bad ? SurveyErrors.OpeningInvalid(bad) : Result.Success();
    }

    private void AssignHeader(SurveyDraft d)
    {
        CustomerId = d.CustomerId == Guid.Empty ? null : d.CustomerId;
        QuoteId = d.QuoteId == Guid.Empty ? null : d.QuoteId;
        ContactName = d.ContactName!.Trim();
        Phone = d.Phone!.Trim();
        Address = d.Address!.Trim();
        City = CrmRules.Clean(d.City);
        VisitDate = d.VisitDate;
        TeamId = d.TeamId == Guid.Empty ? null : d.TeamId;
        Surveyor = CrmRules.Clean(d.Surveyor);
        Notes = CrmRules.Clean(d.Notes);
    }
}

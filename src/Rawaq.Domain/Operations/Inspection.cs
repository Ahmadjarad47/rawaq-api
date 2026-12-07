using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A quality inspection (<c>operations.inspections</c>, spec 08): the checks of one order at stage 2 and what they decided. It is written once and never edited or deleted (R12, a correction is a new
/// inspection) so the rates and the stage history stay honest. The aggregate counts the failed checks (R10), settles the outcome and the stage the order goes to (R11); moving the order is the handler
/// work (through the order stage service, in the same transaction).
/// </summary>
public sealed class Inspection : AuditableEntity
{
    public const int InspectorMaxLength = 80;
    public const int NotesMaxLength = 500;
    public const int ResultNoteMaxLength = 200;
    public const int MaxResults = 100;

    private readonly List<InspectionResult> _results = [];

    private Inspection()
    {
    }

    public Guid OrderId { get; private set; }

    public DateOnly InspectionDate { get; private set; }

    public string Inspector { get; private set; } = string.Empty;

    public InspectionOutcome Outcome { get; private set; }

    /// <summary>R10: the number of failed checks, counted here (a client cannot send it).</summary>
    public int DefectsCount { get; private set; }

    public int StageBefore { get; private set; }

    public int StageAfter { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<InspectionResult> Results => _results;

    /// <summary>R9 and the limits of the text fields; the codes are checked against the lookup by the handler.</summary>
    public static Result Validate(InspectionDraft d, DateOnly today)
    {
        if (d.Date == default || d.Date > today)
        {
            return InspectionErrors.DateInvalid;
        }

        if (d.Inspector?.Trim().Length is not (> 0 and <= InspectorMaxLength))
        {
            return InspectionErrors.InspectorInvalid;
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            return InspectionErrors.NotesInvalid;
        }

        if (d.Outcome is { } outcome && !Enum.IsDefined(outcome))
        {
            return InspectionErrors.OutcomeInvalid;
        }

        var results = d.Results ?? [];
        if (results.Count == 0)
        {
            return InspectionErrors.NoResults;
        }

        if (results.Count > MaxResults || results.Any(r => string.IsNullOrWhiteSpace(r.ItemCode)))
        {
            return InspectionErrors.UnknownItem;
        }

        if (results.Select(r => r.ItemCode!.Trim()).Distinct(StringComparer.Ordinal).Count() != results.Count)
        {
            return InspectionErrors.DuplicateItem;
        }

        return results.Any(r => (r.Note?.Trim().Length ?? 0) > ResultNoteMaxLength) ? InspectionErrors.NotesInvalid : Result.Success();
    }

    /// <summary>
    /// R9 to R11: a new inspection of an order that is at <paramref name="stageBefore"/>. The outcome is the one the client chose or, when missing, the suggestion for the failed checks; the stage after follows
    /// the outcome.
    /// </summary>
    public static Result<Inspection> Record(InspectionDraft draft, int stageBefore, DateOnly today)
    {
        if (Validate(draft, today) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var defects = draft.Results.Count(r => !r.Pass);
        var outcome = draft.Outcome ?? InspectionRules.SuggestOutcome(defects);
        var inspection = new Inspection
        {
            OrderId = draft.OrderId,
            InspectionDate = draft.Date,
            Inspector = draft.Inspector!.Trim(),
            Outcome = outcome,
            DefectsCount = defects,
            StageBefore = stageBefore,
            StageAfter = InspectionRules.StageAfter(outcome),
            Notes = string.IsNullOrWhiteSpace(draft.Notes) ? null : draft.Notes.Trim(),
        };
        var position = 0;
        foreach (var r in draft.Results)
        {
            position++;
            inspection._results.Add(new InspectionResult(inspection.Id, position, r.ItemCode!.Trim(), r.Pass, string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim()));
        }

        return inspection;
    }
}

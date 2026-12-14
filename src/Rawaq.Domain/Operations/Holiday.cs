using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A public holiday (<c>operations.holidays</c>, spec 16 R12): one day with its names. The calendar marks it and the screen asks before a job is put on it; it never blocks a job (Friday and Saturday do, spec 08
/// R16). Added and removed, never edited.
/// </summary>
public sealed class Holiday : AuditableEntity
{
    public const int NameMaxLength = 80;

    private Holiday()
    {
    }

    public DateOnly Day { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? NameEn { get; private set; }

    /// <summary>R12: a day and an Arabic name (80), an optional English one (80). The uniqueness of the day is the handler check (and the unique index).</summary>
    public static Result<Holiday> Create(HolidayDraft draft)
    {
        if (draft.Day is not { } day || day == default)
        {
            return HolidayErrors.DateInvalid;
        }

        if (draft.Name?.Trim().Length is not (> 0 and <= NameMaxLength) || (draft.NameEn?.Trim().Length ?? 0) > NameMaxLength)
        {
            return HolidayErrors.NameInvalid;
        }

        return new Holiday { Day = day, Name = draft.Name.Trim(), NameEn = string.IsNullOrWhiteSpace(draft.NameEn) ? null : draft.NameEn.Trim() };
    }
}

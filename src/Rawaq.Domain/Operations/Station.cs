using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A production station (<c>operations.stations</c>, spec 08): one step of the line with the doors it can do in a day (R2: the slowest active one sets the capacity of the whole line).
/// The four stations are seeded always; they are edited, stopped or deleted from the screen (R6: nothing refers to a station).
/// </summary>
public sealed class Station : AuditableEntity
{
    public const int NameMaxLength = 80;
    public const int MinDoorsPerDay = 1;
    public const int MaxDoorsPerDay = 1000;

    private Station()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? NameEn { get; private set; }

    public StationKind Kind { get; private set; }

    public int DoorsPerDay { get; private set; }

    public bool Active { get; private set; }

    /// <summary>The display order (cutting first, packing last).</summary>
    public int SortOrder { get; private set; }

    /// <summary>R6: the name, the kind and the capacity.</summary>
    public static Result Validate(StationDraft d)
    {
        if (d.Name?.Trim().Length is not (> 0 and <= NameMaxLength) || (d.NameEn?.Trim().Length ?? 0) > NameMaxLength)
        {
            return StationErrors.NameInvalid;
        }

        if (d.Kind is null || !Enum.IsDefined(d.Kind.Value))
        {
            return StationErrors.KindInvalid;
        }

        if (d.SortOrder is < 0 or > 1000)
        {
            return StationErrors.SortOrderInvalid;
        }

        return d.DoorsPerDay is >= MinDoorsPerDay and <= MaxDoorsPerDay ? Result.Success() : StationErrors.InvalidCapacity;
    }

    /// <summary>A new station; <paramref name="nextSortOrder"/> is its position when the draft has none.</summary>
    public static Result<Station> Create(StationDraft draft, int nextSortOrder)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var station = new Station();
        station.Assign(draft, nextSortOrder);
        return station;
    }

    public Result Update(StationDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Assign(draft, SortOrder);
        return Result.Success();
    }

    private void Assign(StationDraft d, int sortOrder)
    {
        Name = d.Name!.Trim();
        NameEn = string.IsNullOrWhiteSpace(d.NameEn) ? null : d.NameEn.Trim();
        Kind = d.Kind!.Value;
        DoorsPerDay = d.DoorsPerDay!.Value;
        Active = d.Active;
        SortOrder = d.SortOrder ?? sortOrder;
    }
}

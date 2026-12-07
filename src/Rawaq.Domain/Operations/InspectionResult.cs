namespace Rawaq.Domain.Operations;

/// <summary>A checked item of an inspection (<c>operations.inspection_results</c>): the check-item code, passed or not, a note. Written once with the inspection, never changed.</summary>
public sealed class InspectionResult
{
    internal InspectionResult(Guid inspectionId, int position, string itemCode, bool pass, string? note)
    {
        InspectionId = inspectionId;
        Position = (short)position;
        ItemCode = itemCode;
        Pass = pass;
        Note = note;
    }

    private InspectionResult()
    {
    }

    public Guid InspectionId { get; private set; }

    /// <summary>The code of a <c>check-item</c> lookup (the pinned kind column is in the configuration).</summary>
    public string ItemCode { get; private set; } = string.Empty;

    public bool Pass { get; private set; }

    public string? Note { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public short Position { get; private set; }
}

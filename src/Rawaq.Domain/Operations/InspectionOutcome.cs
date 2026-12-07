namespace Rawaq.Domain.Operations;

/// <summary>The result of a quality inspection: <c>pass</c> moves the order on, <c>rework</c> sends it back to production, <c>reject</c> keeps it in quality.</summary>
public enum InspectionOutcome
{
    Pass,
    Rework,
    Reject,
}

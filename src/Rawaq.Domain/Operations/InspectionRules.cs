namespace Rawaq.Domain.Operations;

/// <summary>The pure rules of the inspection (the front end <c>suggestOutcome</c> and <c>stageAfter</c>).</summary>
public static class InspectionRules
{
    /// <summary>The stage an order must be at to be inspected (R8): quality.</summary>
    public const int QualityStage = 2;

    /// <summary>R10: no failed check passes, one or two need rework, more are rejected.</summary>
    public static InspectionOutcome SuggestOutcome(int defects) =>
        defects == 0 ? InspectionOutcome.Pass : defects <= 2 ? InspectionOutcome.Rework : InspectionOutcome.Reject;

    /// <summary>R11: pass goes to ready (3), rework back to production (1), reject stays in quality (2).</summary>
    public static int StageAfter(InspectionOutcome outcome) => outcome switch
    {
        InspectionOutcome.Pass => 3,
        InspectionOutcome.Rework => 1,
        _ => QualityStage,
    };
}

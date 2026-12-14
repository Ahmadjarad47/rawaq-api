namespace Rawaq.Domain.Operations;

/// <summary>The writes of the technician app that take an idempotency key (spec 17 section 2.2).</summary>
public static class TechOperations
{
    public const string JobStatus = "job-status";
    public const string JobNote = "job-note";
    public const string VisitDone = "visit-done";
    public const string VisitNote = "visit-note";
    public const string SurveyUpdate = "survey-update";
    public const string SurveySubmit = "survey-submit";

    /// <summary>Kept 30 days (R13).</summary>
    public const int KeepDays = 30;

    public static readonly IReadOnlyList<string> All = [JobStatus, JobNote, VisitDone, VisitNote, SurveyUpdate, SurveySubmit];
}

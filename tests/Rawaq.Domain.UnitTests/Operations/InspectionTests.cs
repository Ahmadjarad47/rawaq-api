using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 08 R8 to R12: the outcome is suggested from the failed checks, the stage after follows the outcome, the defects are counted by the aggregate, and the inspection cannot be changed.</summary>
public sealed class InspectionTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static InspectionResultDraft R(string code, bool pass = true, string? note = null) => new(code, pass, note);

    private static InspectionDraft Draft(InspectionOutcome? outcome, params InspectionResultDraft[] results) =>
        new(Guid.NewGuid(), Today, "  أحمد الكندري ", outcome, " ملاحظة ", results);

    [Theory]
    [InlineData(0, InspectionOutcome.Pass)]
    [InlineData(1, InspectionOutcome.Rework)]
    [InlineData(2, InspectionOutcome.Rework)]
    [InlineData(3, InspectionOutcome.Reject)]
    [InlineData(9, InspectionOutcome.Reject)]
    public void R10_the_suggested_outcome_follows_the_number_of_defects(int defects, InspectionOutcome expected) =>
        Assert.Equal(expected, InspectionRules.SuggestOutcome(defects));

    [Theory]
    [InlineData(InspectionOutcome.Pass, 3)]
    [InlineData(InspectionOutcome.Rework, 1)]
    [InlineData(InspectionOutcome.Reject, 2)]
    public void R11_the_stage_after_follows_the_outcome(InspectionOutcome outcome, int stage) => Assert.Equal(stage, InspectionRules.StageAfter(outcome));

    [Fact]
    public void R10_without_an_outcome_it_is_suggested_and_the_defects_are_the_failed_checks()
    {
        var inspection = Inspection.Record(Draft(null, R("a", false), R("b", false), R("c", false), R("d")), 2, Today).Value;

        Assert.Equal(InspectionOutcome.Reject, inspection.Outcome);
        Assert.Equal(3, inspection.DefectsCount);
        Assert.Equal(2, inspection.StageBefore);
        Assert.Equal(2, inspection.StageAfter);
    }

    [Fact]
    public void An_outcome_the_client_chose_is_kept_whatever_the_defects_and_still_sets_the_stage()
    {
        var inspection = Inspection.Record(Draft(InspectionOutcome.Pass, R("a", false)), 2, Today).Value;

        Assert.Equal(InspectionOutcome.Pass, inspection.Outcome);
        Assert.Equal(1, inspection.DefectsCount);
        Assert.Equal(3, inspection.StageAfter);
    }

    [Fact]
    public void The_text_fields_are_trimmed_and_the_results_keep_their_order_from_one()
    {
        var inspection = Inspection.Record(Draft(null, R("x", true, "  "), R("y", false, " يحتاج معالجة ")), 2, Today).Value;

        Assert.Equal("أحمد الكندري", inspection.Inspector);
        Assert.Equal("ملاحظة", inspection.Notes);
        var results = inspection.Results.OrderBy(r => r.Position).ToList();
        Assert.Equal(["x", "y"], results.Select(r => r.ItemCode));
        Assert.Equal([1, 2], results.Select(r => (int)r.Position));
        Assert.Null(results[0].Note);
        Assert.Equal("يحتاج معالجة", results[1].Note);
    }

    [Fact]
    public void R9_no_results_is_refused()
    {
        var result = Inspection.Record(Draft(null), 2, Today);

        Assert.Equal(InspectionErrors.NoResults, result.Error);
    }

    [Fact]
    public void R9_a_repeated_or_blank_item_is_refused()
    {
        Assert.Equal(InspectionErrors.DuplicateItem, Inspection.Record(Draft(null, R("a"), R(" a ", false)), 2, Today).Error);
        Assert.Equal(InspectionErrors.UnknownItem, Inspection.Record(Draft(null, R("a"), R("  ")), 2, Today).Error);
    }

    [Fact]
    public void The_inspector_the_notes_and_the_date_are_checked()
    {
        var ok = new[] { R("a") };

        Assert.Equal(InspectionErrors.InspectorInvalid, Inspection.Record(new InspectionDraft(Guid.NewGuid(), Today, " ", null, null, ok), 2, Today).Error);
        Assert.Equal(InspectionErrors.InspectorInvalid, Inspection.Record(new InspectionDraft(Guid.NewGuid(), Today, new string('x', 81), null, null, ok), 2, Today).Error);
        Assert.Equal(InspectionErrors.NotesInvalid, Inspection.Record(new InspectionDraft(Guid.NewGuid(), Today, "x", null, new string('n', 501), ok), 2, Today).Error);
        Assert.Equal(InspectionErrors.NotesInvalid, Inspection.Record(Draft(null, R("a", false, new string('n', 201))), 2, Today).Error);
        Assert.Equal(InspectionErrors.DateInvalid, Inspection.Record(new InspectionDraft(Guid.NewGuid(), Today.AddDays(1), "x", null, null, ok), 2, Today).Error);
        Assert.Equal(InspectionErrors.DateInvalid, Inspection.Record(new InspectionDraft(Guid.NewGuid(), default, "x", null, null, ok), 2, Today).Error);
    }

    [Fact]
    public void R12_the_inspection_exposes_no_way_to_change_it_after_it_is_recorded()
    {
        var methods = typeof(Inspection).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(m => m.Name)
            .Where(n => !n.StartsWith("get_", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(methods);
        Assert.All(typeof(Inspection).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly),
            p => Assert.True(p.SetMethod is null || p.SetMethod.IsPrivate, p.Name));
    }
}

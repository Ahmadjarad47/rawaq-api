using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 17 R6 and R7: a field note is 1 to 500 characters on one job or visit, and an idempotency key replays only for its user, operation and target.</summary>
public sealed class TechnicianAppTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void R7_an_empty_note_is_refused(string? text) =>
        Assert.Equal(FieldNoteErrors.Invalid, FieldNote.Create(Guid.NewGuid(), null, Guid.NewGuid(), "بدر", text, Now).Error);

    [Fact]
    public void R7_a_note_over_500_characters_is_refused() =>
        Assert.True(FieldNote.Create(Guid.NewGuid(), null, null, "بدر", new string('x', 501), Now).IsFailure);

    [Fact]
    public void R7_the_note_is_trimmed_and_keeps_its_author_name()
    {
        var job = Guid.NewGuid();
        var note = FieldNote.Create(job, null, null, "  بدر الشمري ", "  الباب الثاني مكسور  ", Now).Value;

        Assert.Equal("الباب الثاني مكسور", note.Text);
        Assert.Equal("بدر الشمري", note.AuthorName);
        Assert.Equal(job, note.JobId);
        Assert.Null(note.TicketId);
        Assert.Equal(Now, note.CreatedAt);
    }

    [Fact]
    public void A_note_belongs_to_exactly_one_owner()
    {
        Assert.Throws<ArgumentException>(() => FieldNote.Create(null, null, null, "x", "نص", Now));
        Assert.Throws<ArgumentException>(() => FieldNote.Create(Guid.NewGuid(), Guid.NewGuid(), null, "x", "نص", Now));
    }

    [Fact]
    public void R6_a_key_replays_only_for_its_user_operation_and_target()
    {
        var (user, target) = (Guid.NewGuid(), Guid.NewGuid());
        var request = new TechRequest(Guid.NewGuid(), user, TechOperations.JobStatus, target, null, Now);

        Assert.True(request.Matches(user, TechOperations.JobStatus, target));
        Assert.False(request.Matches(Guid.NewGuid(), TechOperations.JobStatus, target));
        Assert.False(request.Matches(user, TechOperations.JobNote, target));
        Assert.False(request.Matches(user, TechOperations.JobStatus, Guid.NewGuid()));
    }

    [Fact]
    public void An_unknown_operation_is_a_programming_error() =>
        Assert.Throws<ArgumentException>(() => new TechRequest(Guid.NewGuid(), Guid.NewGuid(), "delete-all", Guid.NewGuid(), null, Now));
}

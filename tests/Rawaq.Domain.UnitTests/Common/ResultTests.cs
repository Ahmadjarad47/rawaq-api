using Rawaq.Domain.Common;

namespace Rawaq.Domain.UnitTests.Common;

public sealed class ResultTests
{
    [Fact]
    public void A_success_has_no_error_and_a_failure_must_have_one()
    {
        var ok = Result.Success();
        var failed = Result.Failure(Error.NotFound("X.NotFound", "غير موجود"));

        Assert.True(ok.IsSuccess);
        Assert.Equal(Error.None, ok.Error);
        Assert.True(failed.IsFailure);
        Assert.Equal(ErrorType.NotFound, failed.Error.Type);
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void Reading_the_value_of_a_failed_result_throws()
    {
        Result<int> failed = Error.Conflict("X.Dup", "مكرر");

        Assert.Throws<InvalidOperationException>(() => failed.Value);
        Assert.Equal(5, Result.Success(5).Value);
    }

    [Fact]
    public void The_stale_version_error_uses_the_catalog_code()
    {
        Assert.Equal("Concurrency.Stale", Error.StaleVersion.Code);
        Assert.Equal(ErrorType.PreconditionFailed, Error.StaleVersion.Type);
    }

    [Fact]
    public void Foundation_errors_carry_stable_codes()
    {
        Assert.Equal("Paging.InvalidCursor", CommonErrors.InvalidCursor.Code);
        Assert.Equal("Sse.TicketInvalid", SseErrors.TicketInvalid.Code);
        Assert.Equal(ErrorType.Unauthorized, SseErrors.TicketInvalid.Type);
    }
}

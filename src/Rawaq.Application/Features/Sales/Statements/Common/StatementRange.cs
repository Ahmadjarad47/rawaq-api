using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Statements.Common;

/// <summary>Spec 20 R21: the period of a statement. No <c>to</c> is today, no <c>from</c> is a year before it; <c>from</c> may not pass <c>to</c> and the period is five years at most.</summary>
internal static class StatementRange
{
    public const int MaxYears = 5;

    public static Result<(DateOnly From, DateOnly To)> Resolve(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? today;
        var start = from ?? end.AddYears(-1).AddDays(1);
        return start > end || start.AddYears(MaxYears) < end ? StatementErrors.RangeInvalid : (start, end);
    }
}

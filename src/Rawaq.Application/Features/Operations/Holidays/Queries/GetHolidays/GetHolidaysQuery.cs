using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Holidays.Common;

namespace Rawaq.Application.Features.Operations.Holidays.Queries.GetHolidays;

/// <summary>Spec 16 R13: the public holidays from <c>From</c> to <c>To</c> (both ends, at most 400 days), by date. The endpoint fills the current year when none is given. Cached 5 minutes (tag <c>holidays</c>).</summary>
public sealed record GetHolidaysQuery(DateOnly From, DateOnly To) : ICachedQuery<IReadOnlyList<HolidayResponse>>
{
    public const int MaxDays = 400;

    public string CacheKey => CacheKeys.For("operations", "holidays:list", ("from", From), ("to", To));

    public IReadOnlyCollection<string> Tags => ["holidays"];

    public TimeSpan? Duration => null;
}

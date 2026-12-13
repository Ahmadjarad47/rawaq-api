using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Holidays.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Operations.Holidays.Queries.GetHolidays;

internal sealed class GetHolidaysQueryHandler(IApplicationDbContext db) : IQueryHandler<GetHolidaysQuery, IReadOnlyList<HolidayResponse>>
{
    public async ValueTask<Result<IReadOnlyList<HolidayResponse>>> Handle(GetHolidaysQuery query, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<HolidayResponse>>(await db.Holidays.AsNoTracking().Where(h => h.Day >= query.From && h.Day <= query.To).OrderBy(h => h.Day)
            .Select(h => new HolidayResponse(h.Id, h.Day, h.Name, h.NameEn, h.Version)).ToListAsync(cancellationToken));
}

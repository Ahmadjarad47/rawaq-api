using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Queries.GetSettings;

internal sealed class GetSettingsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetSettingsQuery, SettingsResponse>
{
    public async ValueTask<Result<SettingsResponse>> Handle(GetSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return settings is null ? SettingsErrors.NotFound : settings.ToResponse(withCommission: true);
    }
}

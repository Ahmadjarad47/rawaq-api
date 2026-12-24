using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>Reads the <see cref="EmailBrand"/> from the settings and the public site address.</summary>
public sealed class EmailBrandLoader(IApplicationDbContext db, IPublicSiteLinks links)
{
    public async Task<EmailBrand> LoadAsync(CancellationToken cancellationToken)
    {
        var s = await db.AppSettings.AsNoTracking()
            .Select(x => new { x.CompanyNameAr, x.CompanyNameEn, x.ContactPhone, x.ContactWhatsapp, x.ContactEmail }).FirstAsync(cancellationToken);
        return new EmailBrand(s.CompanyNameAr, s.CompanyNameEn, s.ContactPhone, s.ContactWhatsapp, s.ContactEmail, links.BaseUrl);
    }
}

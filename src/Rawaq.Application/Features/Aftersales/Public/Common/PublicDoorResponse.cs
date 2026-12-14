using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>
/// What the anonymous door page shows (spec 19 R6): the unit code, the product (with its slug, so the page can show the catalog picture), colour, size, install day, warranty, the next maintenance day, the live ticket
/// and the company phone and WhatsApp. It has no price, no customer name, no phone, no address and no order number. <c>CanRequest</c> is false when the order was cancelled (R4) or the door was taken out of service; <c>Active</c> false says the door is no longer in service (R22: no maintenance day, the reason stays internal).
/// </summary>
public sealed record PublicDoorResponse(
    string Code,
    PublicDoorProduct Product,
    string? Color,
    int? Width,
    int? Height,
    DateOnly InstalledOn,
    PublicDoorWarranty Warranty,
    DateOnly? NextMaintenanceOn,
    PublicDoorTicket? OpenTicket,
    bool CanRequest,
    PublicDoorContact Contact,
    bool Active);





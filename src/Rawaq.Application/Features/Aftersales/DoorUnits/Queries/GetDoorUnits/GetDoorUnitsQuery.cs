using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnits;

/// <summary>A page of door units (spec 19 section 5): one order, a free text (code, customer name, phone), the warranty state (<c>active</c> or <c>expired</c>) and the installing team; newest install first.</summary>
public sealed record GetDoorUnitsQuery(DoorUnitFilter Filter, int Page, int PageSize) : IQuery<PagedList<DoorUnitListItem>>;

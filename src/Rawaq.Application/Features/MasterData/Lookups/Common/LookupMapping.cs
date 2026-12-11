using System.Linq.Expressions;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

internal static class LookupMapping
{
    /// <summary>For <c>Select</c> on a query (translated to SQL).</summary>
    public static readonly Expression<Func<Lookup, LookupResponse>> Projection = l => new LookupResponse(
        l.Id, l.Kind, l.Code, l.NameAr, l.NameEn, l.Active, l.SortOrder, l.Material, l.Shape, l.Hex, l.Price, l.AccKind,
        l.GlassOnly, l.DefaultOn, l.Category, l.DoorTypes, l.Icon, l.DescAr, l.DescEn, l.WarrantyMonths, l.Version);

    private static readonly Func<Lookup, LookupResponse> Compiled = Projection.Compile();

    public static LookupResponse ToResponse(this Lookup lookup) => Compiled(lookup);

    public static LookupEntry ToEntry(this Lookup l) => new(
        l.Code, l.NameAr, l.NameEn, l.Active, l.SortOrder, l.Material, l.Shape, l.Hex, l.Price, l.AccKind,
        l.GlassOnly, l.DefaultOn, l.Category, l.DoorTypes, l.Icon, l.DescAr, l.DescEn);
}

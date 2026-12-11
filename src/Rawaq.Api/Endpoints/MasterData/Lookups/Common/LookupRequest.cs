using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.Common;

/// <summary>
/// The body of create and update. <c>kind</c> is one of the nine kebab-case kinds; <c>code</c> is optional on create (made from the English then
/// the Arabic name) and must match on update. Send only the fields of the kind: <c>material</c> (door-type), <c>shape</c> (door-family),
/// <c>hex</c> (door-color), <c>price</c>/<c>accKind</c>/<c>glassOnly</c>/<c>defaultOn</c> (accessory), <c>category</c>/<c>types</c> (check-item),
/// <c>icon</c>/<c>descAr</c>/<c>descEn</c> (sector), <c>warrantyMonths</c> (door-family, 0 to 120; omit for the default of the settings).
/// </summary>
public sealed record LookupRequest(
    string Kind,
    string? Code,
    string NameAr,
    string? NameEn,
    bool Active,
    int Order,
    string? Material,
    string? Shape,
    string? Hex,
    decimal? Price,
    string? AccKind,
    bool? GlassOnly,
    bool? DefaultOn,
    string? Category,
    IReadOnlyList<string>? Types,
    string? Icon,
    string? DescAr,
    string? DescEn,
    int? WarrantyMonths = null)
{
    public LookupDraft ToDraft() => new(
        Kind ?? string.Empty, Code, NameAr ?? string.Empty, NameEn, Active, Order, Material, Shape, Hex, Price, AccKind,
        GlassOnly, DefaultOn, Category, Types, Icon, DescAr, DescEn, WarrantyMonths);
}

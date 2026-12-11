namespace Rawaq.Domain.MasterData;

/// <summary>
/// Everything a client can send for a lookup (create or update). Fields that do not belong to the kind are ignored and cleared:
/// <c>hex</c> for a colour, <c>price</c>/<c>accKind</c>/<c>glassOnly</c>/<c>defaultOn</c> for an accessory, <c>category</c>/<c>types</c> for a check item,
/// <c>material</c> for a door type, <c>shape</c> for a family, <c>icon</c>/<c>descAr</c>/<c>descEn</c> for a sector, <c>warrantyMonths</c> (0 to 120, part 19) for a family.
/// </summary>
public sealed record LookupDraft(
    string Kind,
    string? Code,
    string NameAr,
    string? NameEn,
    bool Active,
    int Order,
    string? Material = null,
    string? Shape = null,
    string? Hex = null,
    decimal? Price = null,
    string? AccKind = null,
    bool? GlassOnly = null,
    bool? DefaultOn = null,
    string? Category = null,
    IReadOnlyList<string>? Types = null,
    string? Icon = null,
    string? DescAr = null,
    string? DescEn = null,
    int? WarrantyMonths = null);

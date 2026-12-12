using System.Text.Json.Serialization;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

/// <summary>One lookup for the admin screens. Fields of other kinds are omitted; <c>types</c> is a check item door type list (empty = every door).</summary>
public sealed record LookupResponse(
    Guid Id,
    string Kind,
    string Code,
    string NameAr,
    string NameEn,
    bool Active,
    int Order,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Material,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Shape,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Hex,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Price,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AccKind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? GlassOnly,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? DefaultOn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Category,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Types,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Icon,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DescAr,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DescEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WarrantyMonths,
    uint Version);

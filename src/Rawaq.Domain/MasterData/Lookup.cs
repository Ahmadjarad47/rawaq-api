using System.Text.RegularExpressions;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.MasterData;

/// <summary>
/// One entry of one of the nine lists (<c>masterdata.lookups</c>). <see cref="Kind"/> and <see cref="Code"/> never change (R3); the
/// rest is edited through <see cref="Update"/>. Only the fields of the entry's kind are kept (the others are cleared), so each
/// table CHECK matches what the rules allow. Other tables refer to it by (kind, code), never by id.
/// </summary>
public sealed partial class Lookup : AuditableEntity
{
    public const int NameMaxLength = 80;
    public const int IconMaxLength = 30;
    public const int DescriptionMaxLength = 300;
    public const decimal MaxPrice = 999_999_999.999m;
    public const int MaxWarrantyMonths = 120;

    public static readonly IReadOnlyList<string> Materials = ["PVC", "WPVC"];

    /// <summary>The eight shapes the 3D engine and the site art can draw.</summary>
    public static readonly IReadOnlyList<string> Shapes =
        ["plain", "engraved", "modern", "decorative", "concealed", "sliding", "luxury", "glass"];

    public static readonly IReadOnlyList<string> AccessoryKinds = ["handle", "lock", "hinges", "frame", "glass", "other"];

    private Lookup()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public bool Active { get; private set; }

    public int SortOrder { get; private set; }

    public string? Material { get; private set; }

    public string? Shape { get; private set; }

    public string? Hex { get; private set; }

    public decimal? Price { get; private set; }

    public string? AccKind { get; private set; }

    public bool? GlassOnly { get; private set; }

    public bool? DefaultOn { get; private set; }

    /// <summary>A check item's defect category code (a <c>defect-category</c> lookup).</summary>
    public string? Category { get; private set; }

    /// <summary>A check item's door type codes; empty means every door.</summary>
    public string[]? DoorTypes { get; private set; }

    public string? Icon { get; private set; }

    public string? DescAr { get; private set; }

    public string? DescEn { get; private set; }

    /// <summary>Part 19: the warranty months of a door family (0 to 120), or null to use the default of the settings. Only a <c>door-family</c> has it.</summary>
    public short? WarrantyMonths { get; private set; }

    /// <summary>Checks the draft against R1 and R4. A null code is fine here (the handler makes one, R8).</summary>
    public static Result Validate(LookupDraft draft)
    {
        if (!LookupKinds.IsKnown(draft.Kind))
        {
            return LookupErrors.KindInvalid;
        }

        var nameAr = draft.NameAr?.Trim() ?? string.Empty;
        if (nameAr.Length is 0 or > NameMaxLength)
        {
            return LookupErrors.NameRequired;
        }

        if ((draft.NameEn?.Trim().Length ?? 0) > NameMaxLength)
        {
            return LookupErrors.NameInvalid;
        }

        if (draft.Code is not null && !LookupCode.IsValid(draft.Code.Trim()))
        {
            return LookupErrors.CodeInvalid;
        }

        if (draft.Order < 0)
        {
            return LookupErrors.OrderInvalid;
        }

        return draft.Kind switch
        {
            LookupKinds.DoorType => Materials.Contains(draft.Material) ? Result.Success() : LookupErrors.MaterialInvalid,
            LookupKinds.DoorFamily => !Shapes.Contains(draft.Shape) ? LookupErrors.ShapeInvalid : draft.WarrantyMonths is < 0 or > MaxWarrantyMonths ? LookupErrors.WarrantyInvalid : Result.Success(),
            LookupKinds.DoorColor => draft.Hex is not null && HexPattern().IsMatch(draft.Hex) ? Result.Success() : LookupErrors.HexInvalid,
            LookupKinds.Accessory => ValidateAccessory(draft),
            LookupKinds.CheckItem => string.IsNullOrWhiteSpace(draft.Category) ? LookupErrors.CategoryInvalid : Result.Success(),
            LookupKinds.Sector => (draft.Icon?.Trim().Length ?? 0) > IconMaxLength
                || (draft.DescAr?.Trim().Length ?? 0) > DescriptionMaxLength
                || (draft.DescEn?.Trim().Length ?? 0) > DescriptionMaxLength
                    ? LookupErrors.IconInvalid
                    : Result.Success(),
            _ => Result.Success(),
        };
    }

    /// <summary>Builds the entry. The code is final (given or made by the handler).</summary>
    public static Result<Lookup> Create(LookupDraft draft, string code)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        if (!LookupCode.IsValid(code))
        {
            return LookupErrors.CodeInvalid;
        }

        var lookup = new Lookup { Kind = draft.Kind, Code = code };
        lookup.Assign(draft);
        return lookup;
    }

    /// <summary>R3 (kind and code must be unchanged), R1, R4. Clears the fields that do not belong to the kind.</summary>
    public Result Update(LookupDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (draft.Kind != Kind || (draft.Code is not null && draft.Code.Trim() != Code))
        {
            return LookupErrors.CodeImmutable;
        }

        Assign(draft);
        return Result.Success();
    }

    public void SetOrder(int order) => SortOrder = order;

    private static Result ValidateAccessory(LookupDraft draft)
    {
        if (draft.Price is not { } price || price < 0 || price > MaxPrice || decimal.Round(price, 3) != price)
        {
            return LookupErrors.PriceInvalid;
        }

        return AccessoryKinds.Contains(draft.AccKind) ? Result.Success() : LookupErrors.AccKindInvalid;
    }

    private void Assign(LookupDraft d)
    {
        NameAr = d.NameAr.Trim();
        NameEn = d.NameEn?.Trim() ?? string.Empty;
        Active = d.Active;
        SortOrder = d.Order;

        Material = Kind == LookupKinds.DoorType ? d.Material : null;
        Shape = Kind == LookupKinds.DoorFamily ? d.Shape : null;
        WarrantyMonths = Kind == LookupKinds.DoorFamily ? (short?)d.WarrantyMonths : null;
        Hex = Kind == LookupKinds.DoorColor ? d.Hex!.Trim() : null;

        var accessory = Kind == LookupKinds.Accessory;
        Price = accessory ? d.Price : null;
        AccKind = accessory ? d.AccKind : null;
        GlassOnly = accessory ? d.GlassOnly ?? false : null;
        DefaultOn = accessory ? d.DefaultOn ?? false : null;

        var check = Kind == LookupKinds.CheckItem;
        Category = check ? d.Category!.Trim() : null;
        DoorTypes = check ? [.. (d.Types ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal)] : null;

        var sector = Kind == LookupKinds.Sector;
        Icon = sector ? NullIfEmpty(d.Icon) : null;
        DescAr = sector ? NullIfEmpty(d.DescAr) : null;
        DescEn = sector ? NullIfEmpty(d.DescEn) : null;
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexPattern();
}

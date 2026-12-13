using Rawaq.Domain.Common;

namespace Rawaq.Application.Abstractions.Documents;

public static class StickerLayouts
{
    /// <summary>Labels on one A4 sheet.</summary>
    public const int A4PerSheet = 24;

    /// <summary>R20: empty or <c>a4-24</c> is the A4 sheet, <c>label-100x60</c> the thermal label; anything else is <c>Document.InvalidLayout</c>.</summary>
    public static Result<StickerLayout> Parse(string? layout) => layout?.Trim().ToLowerInvariant() switch
    {
        null or "" or "a4-24" => StickerLayout.A424,
        "label-100x60" => StickerLayout.Label100x60,
        _ => ExportErrors.InvalidLayout,
    };

    public static string Key(StickerLayout layout) => layout == StickerLayout.A424 ? "a4-24" : "label-100x60";
}

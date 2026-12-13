using Rawaq.Application.Abstractions.MasterData;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>The accessory choice of a priced line (spec 05 R8), shared by the public quote and the contractor price check so the two never disagree.</summary>
internal static class QuoteAccessories
{
    /// <summary>R8: the requested codes (repeats removed) must all be allowed for the line; null means one is not.</summary>
    public static List<LookupEntry>? Choose(IReadOnlyList<string> codes, List<LookupEntry> allowed)
    {
        var chosen = new List<LookupEntry>();
        foreach (var code in codes.Select(c => c?.Trim() ?? string.Empty).Distinct(StringComparer.Ordinal))
        {
            var entry = allowed.Find(a => a.Code == code);
            if (entry is null)
            {
                return null;
            }

            chosen.Add(entry);
        }

        return chosen;
    }

    /// <summary>The accessories a line may have: the active ones, the glass-only ones only for a glass door. Without a choice (null) the default ones are taken.</summary>
    public static List<LookupEntry>? ForLine(IReadOnlyList<LookupEntry> activeAccessories, bool isGlass, IReadOnlyList<string>? requested)
    {
        var allowed = activeAccessories.Where(a => a.GlassOnly != true || isGlass).ToList();
        return requested is null ? allowed.Where(a => a.DefaultOn == true).ToList() : Choose(requested, allowed);
    }
}

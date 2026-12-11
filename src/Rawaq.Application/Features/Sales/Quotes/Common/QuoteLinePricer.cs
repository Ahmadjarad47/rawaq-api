using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// Prices quote lines from identifiers and sizes (spec 05 R3, R4, R7, R8): the products and the accessory prices come from the database and the lookups, never from the request. Shared by the public
/// request (part 05) and the conversion of a site survey (part 21), so both decide a price in one place.
/// </summary>
internal sealed class QuoteLinePricer(IApplicationDbContext db, IMasterDataReader master)
{
    private const string GlassShape = "glass";

    /// <summary>R3, R4, R7, R8: loads the products and the accessory prices and prices every line (the request carries no price).</summary>
    public async Task<Result<List<QuoteLineDraft>>> PriceAsync(IReadOnlyList<QuoteLineInput> inputs, CancellationToken cancellationToken)
    {
        if (inputs.Count == 0)
        {
            return new List<QuoteLineDraft>();
        }

        var ids = inputs.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Include(p => p.Colors).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var accessories = (await master.GetLookupsAsync(LookupKinds.Accessory, cancellationToken)).Where(a => a.Active).ToList();
        var families = (await master.GetLookupsAsync(LookupKinds.DoorFamily, cancellationToken)).ToDictionary(f => f.Code, f => f.Shape, StringComparer.Ordinal);

        var lines = new List<QuoteLineDraft>(inputs.Count);
        foreach (var input in inputs)
        {
            if (!products.TryGetValue(input.ProductId, out var product) || !product.Active)
            {
                return QuoteErrors.ProductUnavailable;
            }

            var color = input.Color.Trim();
            if (!product.ColorCodes.Contains(color, StringComparer.Ordinal))
            {
                return QuoteErrors.ColorNotOffered;
            }

            var isGlass = families.GetValueOrDefault(product.Family) == GlassShape;
            var allowed = accessories.Where(a => a.GlassOnly != true || isGlass).ToList();
            var chosen = input.AccessoryIds is null
                ? allowed.Where(a => a.DefaultOn == true).ToList()
                : ChooseAccessories(input.AccessoryIds, allowed);
            if (chosen is null)
            {
                return QuoteErrors.AccessoryNotAllowed;
            }

            var unitPrice = QuotePricing.ScaledUnitPrice(product.Price, input.Width, input.Height, product.Width, product.Height);
            lines.Add(new QuoteLineDraft(
                product.Id,
                product.Name,
                product.NameEn,
                product.Type,
                product.Family,
                color,
                input.Width,
                input.Height,
                input.Qty,
                unitPrice,
                [.. chosen.Select(a => new QuoteAccessoryDraft(a.Code, a.Ar, a.En, a.Price ?? 0m))]));
        }

        return lines;
    }

    /// <summary>R8: the requested codes (repeats removed) must all be allowed for the line; null means one is not.</summary>
    private static List<LookupEntry>? ChooseAccessories(IReadOnlyList<string> codes, List<LookupEntry> allowed)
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
}

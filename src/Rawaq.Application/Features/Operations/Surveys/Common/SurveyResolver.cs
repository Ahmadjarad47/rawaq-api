using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>
/// Turns a survey request into the drafts the domain takes (spec 21 R2, R3, R6): the name, phone and city come from the request, else from the customer, else from the quote; the customer must exist and be
/// active, the quote must exist, the team must exist and be active; a product must exist (an inactive one is fine in a draft), a colour must be one of its colours and the accessories must be allowed for it
/// (spec 05 R8). The shape of the fields and of the openings is the domain's (R1, R5).
/// </summary>
internal static class SurveyResolver
{
    private const string GlassShape = "glass";

    public static async Task<Result<(SurveyDraft Draft, IReadOnlyList<SurveyOpeningDraft> Openings)>> ResolveAsync(
        IApplicationDbContext db, IMasterDataReader master, ISurveyInput input, CancellationToken cancellationToken)
    {
        string? name = input.ContactName, phone = input.Phone, city = input.City;

        if (input.CustomerId is { } customerId)
        {
            var customer = await db.Customers.AsNoTracking().Where(c => c.Id == customerId && c.Status == CustomerStatus.Active)
                .Select(c => new { c.Name, c.Phone, c.City }).FirstOrDefaultAsync(cancellationToken);
            if (customer is null)
            {
                return SurveyErrors.CustomerNotFound;
            }

            name = Pick(name, customer.Name);
            phone = Pick(phone, customer.Phone);
            city = Pick(city, customer.City);
        }

        if (input.QuoteId is { } quoteId)
        {
            var quote = await db.Quotes.AsNoTracking().Where(q => q.Id == quoteId).Select(q => new { q.CustomerName, q.Phone, q.City }).FirstOrDefaultAsync(cancellationToken);
            if (quote is null)
            {
                return SurveyErrors.QuoteNotFound;
            }

            name = Pick(name, quote.CustomerName);
            phone = Pick(phone, quote.Phone);
            city = Pick(city, quote.City);
        }

        if (input.TeamId is { } teamId && !await db.Teams.AsNoTracking().AnyAsync(t => t.Id == teamId && t.Active, cancellationToken))
        {
            return SurveyErrors.TeamNotFound;
        }

        var openings = (input.Openings ?? []).Select(o => new SurveyOpeningDraft(
            o.ClientId, o.Label, o.Width, o.Height, o.WallDepth, o.Direction ?? default, o.ProductId, o.Color, o.AccessoryCodes, o.Qty, o.Notes)).ToList();
        if (await CheckProductsAsync(db, master, openings, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var draft = new SurveyDraft(input.ClientId, input.CustomerId, input.QuoteId, name, phone, input.Address, city, input.VisitDate ?? default, input.TeamId, input.Surveyor, input.Notes);
        return (draft, openings);
    }

    /// <summary>R6.</summary>
    private static async Task<Result> CheckProductsAsync(IApplicationDbContext db, IMasterDataReader master, List<SurveyOpeningDraft> openings, CancellationToken cancellationToken)
    {
        var ids = openings.Where(o => o.ProductId is { } id && id != Guid.Empty).Select(o => o.ProductId!.Value).Distinct().ToList();
        var products = ids.Count == 0
            ? []
            : await db.Products.AsNoTracking().Include(p => p.Colors).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        List<LookupEntry>? accessories = null;
        Dictionary<string, string?>? families = null;
        foreach (var opening in openings)
        {
            Rawaq.Domain.Catalog.Product? product = null;
            if (opening.ProductId is { } id && id != Guid.Empty && !products.TryGetValue(id, out product))
            {
                return SurveyErrors.ProductNotFound;
            }

            if (product is not null && !string.IsNullOrWhiteSpace(opening.Color) && !product.ColorCodes.Contains(opening.Color.Trim(), StringComparer.Ordinal))
            {
                return SurveyErrors.ColorNotOffered;
            }

            if (opening.AccessoryCodes is { Count: > 0 } codes)
            {
                accessories ??= [.. (await master.GetLookupsAsync(LookupKinds.Accessory, cancellationToken)).Where(a => a.Active)];
                families ??= (await master.GetLookupsAsync(LookupKinds.DoorFamily, cancellationToken)).ToDictionary(f => f.Code, f => f.Shape, StringComparer.Ordinal);
                var isGlass = product is not null && families.GetValueOrDefault(product.Family) == GlassShape;
                var allowed = accessories.Where(a => a.GlassOnly != true || isGlass).Select(a => a.Code).ToHashSet(StringComparer.Ordinal);
                if (codes.Any(c => !allowed.Contains(c.Trim())))
                {
                    return SurveyErrors.AccessoryNotAllowed;
                }
            }
        }

        return Result.Success();
    }

    private static string? Pick(string? own, string? fallback) => string.IsNullOrWhiteSpace(own) ? fallback : own;
}

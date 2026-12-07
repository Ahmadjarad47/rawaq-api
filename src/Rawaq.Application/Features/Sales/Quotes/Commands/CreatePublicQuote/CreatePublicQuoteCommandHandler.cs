using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.CreatePublicQuote;

internal sealed partial class CreatePublicQuoteCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    INumberAllocator numbers,
    IMasterDataReader master,
    IActivityLog activity,
    IClock clock,
    ILogger<CreatePublicQuoteCommandHandler> logger) : ICommandHandler<CreatePublicQuoteCommand, PublicQuoteResponse>
{
    private const decimal ClientTotalTolerance = 0.0005m;
    private const string QuoteScope = "quote";
    private const string GlassShape = "glass";

    public async ValueTask<Result<PublicQuoteResponse>> Handle(CreatePublicQuoteCommand command, CancellationToken cancellationToken)
    {
        var source = command.Source == "contact" ? QuoteSource.Contact : QuoteSource.Configurator;
        var inputs = command.Lines ?? [];
        var draft = new QuoteDraft(command.CustomerName, command.Phone, command.Email, command.City, command.Notes, source, command.Eta);
        if (Quote.Validate(draft, inputs.Count) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var priced = await PriceAsync(inputs, cancellationToken);
        if (priced.IsFailure)
        {
            return priced.Error;
        }

        var number = await numbers.NextAsync(QuoteScope, 0, cancellationToken);
        var created = Quote.Create(Quote.FormatNo(number), draft, priced.Value, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var quote = created.Value;
        if (command.ClientTotal is { } clientTotal && Math.Abs(clientTotal - quote.Total) > ClientTotalTolerance)
        {
            LogClientTotalDiffers(logger, quote.No, clientTotal, quote.Total);
        }

        db.Quotes.Add(quote);
        activity.Write(ActivityKind.Quote, ActivityTexts.QuoteReceived(quote.No, quote.CustomerName), new ActivitySubject("quotes", quote.Id, quote.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return quote.ToPublicResponse();
    }

    /// <summary>R3, R4, R7, R8: loads the products and the accessory prices and prices every line (the request carries no price).</summary>
    private async Task<Result<List<QuoteLineDraft>>> PriceAsync(IReadOnlyList<QuoteLineInput> inputs, CancellationToken cancellationToken)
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Quote {No}: the browser total {ClientTotal} differs from the server total {ServerTotal} (stale master data in the browser)")]
    private static partial void LogClientTotalDiffers(ILogger logger, string no, decimal clientTotal, decimal serverTotal);
}

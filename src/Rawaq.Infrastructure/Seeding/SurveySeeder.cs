using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 21 starts with (spec 21 section 7). Always: nothing (the <c>survey</c> counter is created by its first number). Development only (<c>Seed:Demo=true</c>, while the surveys table is empty): four
/// surveys, <c>SRV-year-00001..00004</c>: a draft with an opening outside the size limits, a submitted one ready to convert (6 openings, 4 of them identical), a big submitted one with 14 different groups (to try the
/// split into two quotes) and a converted one with its quote. Needs the catalog, customers, sales and operations seeds first.
/// </summary>
public sealed class SurveySeeder(
    ApplicationDbContext db, IDbLocks locks, INumberAllocator numbers, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "surveys:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("Seed:Demo"))
        {
            return;
        }

        if (!environment.AllowsDemoData())
        {
            throw new InvalidOperationException("Seed:Demo is allowed only in Development.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            if (!await db.Surveys.AnyAsync(token))
            {
                await SeedSurveysAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Survey seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedSurveysAsync(CancellationToken cancellationToken)
    {
        var products = await db.Products.AsNoTracking().Include(p => p.Colors).Where(p => p.Active).OrderBy(p => p.Slug).ToListAsync(cancellationToken);
        if (products.Count == 0)
        {
            return;
        }

        var customers = await db.Customers.AsNoTracking().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Take(3).ToListAsync(cancellationToken);
        var teamId = await db.Teams.AsNoTracking().Where(t => t.Active).OrderBy(t => t.Name).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
        var today = clock.Today;
        var now = clock.UtcNow;
        var year = today.Year;

        SurveyOpeningDraft Opening(string room, int width, int height, OpeningDirection direction, int product, int color = 0, int qty = 1, string? notes = null, int? wall = 20)
        {
            var p = products[product % products.Count];
            return new SurveyOpeningDraft(Guid.CreateVersion7(), room, width, height, wall, direction, p.Id, p.ColorCodes[color % p.ColorCodes.Count], null, qty, notes);
        }

        // 1. A draft with one opening outside the limits (the bathroom has no product yet).
        var draft = Survey.Create(
            Survey.FormatNo(year, 1),
            new SurveyDraft(Guid.CreateVersion7(), customers.ElementAtOrDefault(0)?.Id, null, customers.ElementAtOrDefault(0)?.Name ?? "عميل تجريبي", customers.ElementAtOrDefault(0)?.Phone ?? "+965 9900 1001",
                "قطعة 4، شارع 12، منزل 7", customers.ElementAtOrDefault(0)?.City ?? "حولي", today.AddDays(1), teamId, "خالد الرشيدي", "الزيارة الأولى، المالك يرغب بأبواب خشبية للغرف."),
            [
                Opening("المدخل الرئيسي", 110, 240, OpeningDirection.Double, 0, notes: "باب رئيسي بزجاج"),
                Opening("غرفة النوم", 90, 210, OpeningDirection.LeftIn, 1),
                new SurveyOpeningDraft(Guid.CreateVersion7(), "الحمام (فتحة كبيرة)", 300, 300, null, OpeningDirection.Sliding, null, null, null, 1, "المقاس يحتاج مراجعة"),
            ],
            today).Value;

        // 2. A submitted survey ready to convert: six openings, four of them identical (same product, colour and size), so three quote lines.
        var ready = Survey.Create(
            Survey.FormatNo(year, 2),
            new SurveyDraft(Guid.CreateVersion7(), customers.ElementAtOrDefault(1)?.Id, null, customers.ElementAtOrDefault(1)?.Name ?? "شركة الأفق", customers.ElementAtOrDefault(1)?.Phone ?? "+965 2255 0909",
                "برج الأمل، الدور 12", customers.ElementAtOrDefault(1)?.City ?? "الجهراء", today.AddDays(-2), teamId, "ناصر العجمي", null),
            [
                Opening("غرفة 1", 90, 210, OpeningDirection.LeftIn, 0),
                Opening("غرفة 2", 90, 210, OpeningDirection.RightIn, 0),
                Opening("غرفة 3", 90, 210, OpeningDirection.LeftOut, 0),
                Opening("غرفة 4", 90, 210, OpeningDirection.RightOut, 0),
                Opening("المطبخ", 100, 220, OpeningDirection.LeftIn, 1, 1),
                Opening("المدخل", 110, 240, OpeningDirection.Double, 2),
            ],
            today).Value;
        Require(ready.Submit(new Rawaq.Domain.MasterData.SizeLimits(30, 1000, 30, 1000), now.AddDays(-2)), "survey 2");

        // 3. A big submitted survey: 14 different groups, which the conversion splits into two quotes (10 + 4).
        var bigOpenings = Enumerable.Range(0, 14).Select(i => Opening($"وحدة {i + 1}", 80 + (i * 5), 200 + (i * 2), i % 2 == 0 ? OpeningDirection.LeftIn : OpeningDirection.RightIn, i, i)).ToList();
        var big = Survey.Create(
            Survey.FormatNo(year, 3),
            new SurveyDraft(Guid.CreateVersion7(), customers.ElementAtOrDefault(2)?.Id, null, customers.ElementAtOrDefault(2)?.Name ?? "مجمع الفنار", customers.ElementAtOrDefault(2)?.Phone ?? "+965 2244 1100",
                "مجمع الفنار السكني، المبنى B", customers.ElementAtOrDefault(2)?.City ?? "الفروانية", today.AddDays(-1), teamId, "سعد المطيري", "مشروع كبير، يُقسَّم لعدة عروض."),
            bigOpenings,
            today).Value;
        Require(big.Submit(new Rawaq.Domain.MasterData.SizeLimits(30, 1000, 30, 1000), now.AddDays(-1)), "survey 3");

        // 4. A converted survey with the quote it became (priced as the conversion does, without accessories).
        var converted = Survey.Create(
            Survey.FormatNo(year, 4),
            new SurveyDraft(Guid.CreateVersion7(), null, null, "منى عبدالرحمن", "+965 9977 1020", "مشرف، قطعة 2، شارع 5", "مشرف", today.AddDays(-5), teamId, "خالد الرشيدي", null),
            [
                Opening("غرفة الماستر", 100, 230, OpeningDirection.RightIn, 1, qty: 2),
                Opening("غرفة الأطفال", 90, 210, OpeningDirection.LeftIn, 1),
            ],
            today).Value;
        var line = converted.Openings.OrderBy(o => o.Position).First();
        var convertedProduct = products.Find(p => p.Id == line.ProductId)!;
        var quoteLine = new QuoteLineDraft(
            convertedProduct.Id, convertedProduct.Name, convertedProduct.NameEn, convertedProduct.Type, convertedProduct.Family, line.Color!, 100, 230, 2,
            QuotePricing.ScaledUnitPrice(convertedProduct.Price, 100, 230, convertedProduct.Width, convertedProduct.Height), []);
        var line2 = converted.Openings.OrderBy(o => o.Position).Last();
        var quoteLine2 = new QuoteLineDraft(
            convertedProduct.Id, convertedProduct.Name, convertedProduct.NameEn, convertedProduct.Type, convertedProduct.Family, line2.Color!, 90, 210, 1,
            QuotePricing.ScaledUnitPrice(convertedProduct.Price, 90, 210, convertedProduct.Width, convertedProduct.Height), []);
        var quote = Quote.Create(
            await FreeQuoteNoAsync(cancellationToken), new QuoteDraft(converted.ContactName, converted.Phone, null, converted.City, "من القياس " + converted.No, QuoteSource.Survey, null), [quoteLine, quoteLine2], now.AddDays(-4), converted.Id).Value;
        Require(converted.Submit(new Rawaq.Domain.MasterData.SizeLimits(30, 1000, 30, 1000), now.AddDays(-5)), "survey 4");
        Require(converted.MarkConverted(now.AddDays(-4)), "survey 4 convert");

        db.Surveys.AddRange(draft, ready, big, converted);
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(cancellationToken);

        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('survey', {0}, 4) ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, 4)",
            [year],
            cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('quote', 0, 3) ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, 3)",
            cancellationToken);
    }

    /// <summary>
    /// <c>Q-0003</c> on a fresh database (what the other demo quotes leave free). A database that already holds quotes (the surveys table was emptied, or real
    /// quotes were made first) gets the next free number of the quote sequence instead, so a re-seed never collides with <c>ix_quotes_no</c>.
    /// </summary>
    private async Task<string> FreeQuoteNoAsync(CancellationToken cancellationToken)
    {
        var no = Quote.FormatNo(3);
        while (await db.Quotes.AnyAsync(q => q.No == no, cancellationToken))
        {
            no = Quote.FormatNo(await numbers.NextAsync("quote", 0, cancellationToken));
        }

        return no;
    }

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad survey seed ({what}): {result.Error.Code}");
        }
    }
}

public static class SurveySeedingExtensions
{
    /// <summary>Seeds the four development surveys (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedSurveysAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SurveySeeder>().SeedAsync(cancellationToken);
    }
}

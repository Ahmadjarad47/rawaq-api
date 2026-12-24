using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 22 starts with (spec 22 section 6). Always: the <c>lost-reason</c> lookups and the <c>quote-reminder</c> template (by the master data and messaging seeds), and the quote settings
/// defaults (the column defaults). Development only (<c>Seed:Demo=true</c>, once: while no quote was lost with a reason): nine contact quotes that make the follow-up screens and the win/loss report
/// show something: two whose follow-up is today or earlier (with <c>Q-0002</c> of part 05 that makes three), two that end within two days, one that ended five days ago and four lost ones with
/// different reasons, created in different months. Needs the sales seed first.
/// </summary>
public sealed class QuoteFollowUpSeeder(ApplicationDbContext db, IDbLocks locks, INumberAllocator numbers, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "quotes:followup-seed";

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
            if (!await db.Quotes.AnyAsync(q => q.LostReason != null, token))
            {
                await SeedQuotesAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Quote follow-up seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedQuotesAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var now = clock.UtcNow;

        // (name, phone, days ago created, valid until offset, follow-up offset or null, contacted, lost reason)
        (string Name, string Phone, int CreatedDaysAgo, int ValidOffset, int? FollowOffset, bool Contacted, string? Lost)[] plan =
        [
            ("شركة النخيل للمقاولات", "+965 2255 0101", 6, 8, 0, false, null),
            ("مكتب الريان الهندسي", "+965 2255 0102", 9, 5, -1, true, null),
            ("فيلا أبو يوسف", "+965 9900 0103", 12, 1, 4, true, null),
            ("مجمع الصباح السكني", "+965 2255 0104", 13, 2, 5, false, null),
            ("عمارة السالمية", "+965 9900 0105", 20, -5, null, true, null),
            ("برج الشويخ", "+965 2255 0106", 95, 0, null, false, "price"),
            ("فندق الخليج الصغير", "+965 2255 0107", 70, 0, null, true, "lead-time"),
            ("شركة الواحة", "+965 9900 0108", 40, 0, null, true, "competitor"),
            ("مدرسة المستقبل", "+965 2255 0109", 25, 0, null, false, "no-response"),
        ];

        foreach (var row in plan)
        {
            var created = now.AddDays(-row.CreatedDaysAgo);
            var draft = new QuoteDraft(row.Name, row.Phone, null, "الكويت", "نحتاج عرض سعر لأبواب المشروع", QuoteSource.Contact, null);
            var made = Quote.Create(Quote.FormatNo(await numbers.NextAsync("quote", 0, cancellationToken)), draft, [], created);
            if (made.IsFailure)
            {
                throw new InvalidOperationException($"Bad quote follow-up seed {row.Name}: {made.Error.Code}");
            }

            var quote = made.Value;
            if (row.Lost is { } reason)
            {
                Require(quote.ChangeStatus(QuoteStatus.Lost, new QuoteStatusChange(created.AddDays(3), today, QuoteSchedule.DefaultFollowUpDays, reason, null), out _), row.Name);
            }
            else if (row.Contacted)
            {
                Require(quote.LogContact(created.AddDays(1), today, QuoteSchedule.DefaultFollowUpDays, null, null), row.Name);
            }

            db.Quotes.Add(quote);
            await db.SaveChangesAsync(cancellationToken);

            // The save stamps "now": move the dates back to the plan (the follow-up of an open quote may be in the past).
            var id = quote.Id;
            var valid = today.AddDays(row.ValidOffset);
            var follow = row.FollowOffset is { } offset ? today.AddDays(offset) : (DateOnly?)null;
            // An open quote with an end date is an offer (a contact message never expires); the lost ones stay contact messages.
            var source = row.Lost is null ? QuoteSource.Configurator : QuoteSource.Contact;
            var changedAt = row.Lost is null ? created : created.AddDays(3);
            await db.Quotes.Where(q => q.Id == id).ExecuteUpdateAsync(
                s => s.SetProperty(q => q.Source, source).SetProperty(q => q.CreatedAt, created).SetProperty(q => q.StatusChangedAt, changedAt)
                    .SetProperty(q => q.ValidUntil, valid).SetProperty(q => q.FollowUpAt, follow),
                cancellationToken);
        }
    }

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad quote follow-up seed ({what}): {result.Error.Code}");
        }
    }
}

public static class QuoteFollowUpSeedingExtensions
{
    /// <summary>Seeds the development quotes of part 22 (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedQuoteFollowUpAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<QuoteFollowUpSeeder>().SeedAsync(cancellationToken);
    }
}

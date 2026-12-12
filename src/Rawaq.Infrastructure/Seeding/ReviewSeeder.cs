using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 25 starts with (spec 25 section 7). Always: nothing here (the settings default through the column defaults, the request template is added by the messaging seeder, and the migration makes no review for the
/// orders that were already installed). Development only (<c>Seed:Demo=true</c>): while there are no reviews, up to eight reviews with different states and stars on the seed orders at the Installed stage, three of them
/// approved with the customer's consent.
/// </summary>
public sealed class ReviewSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "reviews:seed";

    private sealed record Sample(int Rating, string? Comment, string Name, bool Consent, ReviewModeration? Moderation, bool Submitted);

    private static readonly Sample[] Samples =
    [
        new(5, "تركيب نظيف وسريع، والفريق التزم بالموعد. شكراً لكم.", "أحمد", true, ReviewModeration.Approve, true),
        new(5, "أبواب ممتازة وتشطيب أنيق.", "سارة", true, ReviewModeration.Approve, true),
        new(4, "الجودة ممتازة، تأخر التركيب ساعة واحدة فقط.", "خالد", true, ReviewModeration.Approve, true),
        new(5, "خدمة محترمة.", "منى", true, null, true),
        new(2, "الباب يحتاج ضبطاً بعد التركيب ولم يتصل أحد للمتابعة.", "فهد", false, null, true),
        new(3, "جيد بشكل عام.", "نورة", true, ReviewModeration.Hide, true),
        new(0, null, string.Empty, false, null, false),
        new(0, null, string.Empty, false, null, false),
    ];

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
            if (!await db.Reviews.AnyAsync(token))
            {
                await SeedReviewsAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Review seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedReviewsAsync(CancellationToken cancellationToken)
    {
        var orders = await db.Orders.AsNoTracking().Where(o => o.Stage == OrderStages.Installed && o.Status != OrderStatus.Cancelled).OrderBy(o => o.No).Take(Samples.Length).ToListAsync(cancellationToken);
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.ReviewLinkValidDays }).FirstAsync(cancellationToken);
        var now = clock.UtcNow;
        var today = clock.Today;
        for (var i = 0; i < orders.Count; i++)
        {
            var order = orders[i];
            var sample = Samples[i];
            var team = await db.DoorUnits.AsNoTracking().Where(u => u.OrderId == order.Id).Select(u => u.InstalledByTeamId).FirstOrDefaultAsync(cancellationToken);
            var customerCity = await db.Customers.AsNoTracking().Where(c => c.Id == order.CustomerId).Select(c => c.City).FirstOrDefaultAsync(cancellationToken);
            var family = await db.Set<OrderItem>().AsNoTracking().Where(x => x.OrderId == order.Id).Join(db.Products, x => x.ProductId, p => p.Id, (x, p) => p.Family).FirstOrDefaultAsync(cancellationToken);
            var review = Review.Prepare(new ReviewDraft(order.Id, team, KuwaitDaysFrom(order.StageChangedAt), customerCity, family));
            db.Reviews.Add(review);
            if (i >= Samples.Length - 1)
            {
                continue; // the last one stays pending
            }

            review.MarkRequested(now.AddDays(-(10 - i)), today.AddDays(-(10 - i)), settings.ReviewLinkValidDays);
            if (!sample.Submitted)
            {
                continue;
            }

            Require(review.Submit(new ReviewSubmission(sample.Rating, sample.Comment, sample.Name, sample.Consent), sample.Name, now.AddDays(-(9 - i)), today), "submit");
            if (sample.Moderation is { } action)
            {
                Require(review.Moderate(action, null, now.AddDays(-(8 - i)), null), "moderate");
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static DateOnly KuwaitDaysFrom(DateTimeOffset instant) => DateOnly.FromDateTime(instant.ToOffset(TimeSpan.FromHours(3)).DateTime);

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad review seed ({what}): {result.Error.Code}");
        }
    }
}

public static class ReviewSeedingExtensions
{
    /// <summary>Seeds the development reviews (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedReviewsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReviewSeeder>().SeedAsync(cancellationToken);
    }
}

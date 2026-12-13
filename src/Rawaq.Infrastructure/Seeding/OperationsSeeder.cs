using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 08 starts with (spec 08 section 6). Always (every environment, while the stations table is empty): the four stations of the line, because the estimates need a production line and the
/// screen only edits it. Development only (<c>Seed:Demo=true</c>): the four teams, the ten jobs <c>j1..j10</c> and the twelve inspections <c>qi1..qi12</c> of the front end seeds, tied to the seed orders by
/// their number, each group while its own table is empty. The rows go in directly: no stage effect is applied (the order stages come from the part 06 seed), and the job days that fall on a Friday or a
/// Saturday move to the nearest working day (forward for today and later, back for the past). Part 16 (development only) links the first installer to the demo installer account and adds two holidays
/// next month. Needs the order seed and the identity seed first.
/// </summary>
public sealed class OperationsSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "operations:seed";
    private const string DemoTechnicianEmail = "bader@rawaq.example";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var demo = configuration.GetValue<bool>("Seed:Demo");
        if (demo && !environment.AllowsDemoData())
        {
            throw new InvalidOperationException("Seed:Demo is allowed only in Development.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            if (!await db.Stations.AnyAsync(token))
            {
                SeedStations();
                await db.SaveChangesAsync(token);
            }

            if (!demo)
            {
                return Result.Success();
            }

            if (!await db.Teams.AnyAsync(token))
            {
                SeedTeams();

                // Part 24, development only: commission rates so the team report has a column to show (the rates are 0, off, everywhere else).
                if (await db.AppSettings.FirstOrDefaultAsync(token) is { } settings && settings.Commission == CommissionSettings.Defaults)
                {
                    Require(settings.UpdateCommission(new CommissionSettings(2m, 5m)), "commission rates");
                }

                await db.SaveChangesAsync(token);
                await LinkDemoTechnicianAsync(token);
            }

            // Part 16, development only: two public holidays next month so the calendar shows how one looks.
            if (!await db.Holidays.AnyAsync(token))
            {
                SeedHolidays();
                await db.SaveChangesAsync(token);
            }

            var orders = await OrdersAsync(token);
            if (!await db.Jobs.AnyAsync(token))
            {
                await SeedJobsAsync(orders, token);
            }

            if (!await db.Inspections.AnyAsync(token))
            {
                await SeedInspectionsAsync(orders, token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Operations seeding failed: {result.Error.Code}");
        }
    }

    private void SeedStations()
    {
        foreach (var seed in OperationsSeedCatalog.Stations)
        {
            var station = Station.Create(new StationDraft(seed.Name, seed.NameEn, seed.Kind, seed.DoorsPerDay, true, seed.Number), seed.Number);
            db.Stations.Add(station.IsSuccess ? station.Value : throw new InvalidOperationException($"Bad station seed {seed.Number}: {station.Error.Code}"));
        }
    }

    /// <summary>Part 16, development only: the first member of the first installation team is the demo installer account (<c>bader@rawaq.example</c>), so the technician app has someone to sign in as.</summary>
    private async Task LinkDemoTechnicianAsync(CancellationToken cancellationToken)
    {
        var userId = await db.Users.Where(u => u.Email == DemoTechnicianEmail && u.DeletedAt == null).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
        var seed = OperationsSeedCatalog.Teams.First(t => t.Kind == TeamKind.Installation);
        var team = await db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Name == seed.Name, cancellationToken);
        if (userId is null || team is null || team.Members.Any(m => m.UserId is not null))
        {
            return;
        }

        var members = team.Members.OrderBy(m => m.Position).Select((m, i) => new TeamMemberDraft(m.Name, i == 0 ? userId : null)).ToList();
        Require(team.Update(new TeamDraft(team.Name, team.NameEn, team.Kind, members, team.Active), clock.UtcNow, null), "demo technician link");
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Part 16, development only: two holidays on Sunday to Thursday days of the next month.</summary>
    private void SeedHolidays()
    {
        var first = new DateOnly(clock.Today.Year, clock.Today.Month, 1).AddMonths(1);
        var days = Enumerable.Range(0, 28).Select(first.AddDays).Where(d => !JobRules.IsWeekend(d)).ToList();
        (int Index, string Name, string NameEn)[] seeds = [(7, "عطلة رسمية", "Public holiday"), (8, "عطلة رسمية (اليوم الثاني)", "Public holiday (day 2)")];
        foreach (var (index, name, nameEn) in seeds)
        {
            var holiday = Holiday.Create(new HolidayDraft(days[index], name, nameEn));
            db.Holidays.Add(holiday.IsSuccess ? holiday.Value : throw new InvalidOperationException($"Bad holiday seed: {holiday.Error.Code}"));
        }
    }

    private void SeedTeams()
    {
        foreach (var seed in OperationsSeedCatalog.Teams)
        {
            var team = Team.Create(new TeamDraft(seed.Name, seed.NameEn, seed.Kind, seed.Members, true));
            db.Teams.Add(team.IsSuccess ? team.Value : throw new InvalidOperationException($"Bad team seed {seed.Number}: {team.Error.Code}"));
        }
    }

    private async Task SeedJobsAsync(Dictionary<int, (Guid Id, string No)> orders, CancellationToken cancellationToken)
    {
        var teams = await db.Teams.AsNoTracking().ToDictionaryAsync(t => t.Name, t => t.Id, cancellationToken);
        var today = clock.Today;
        var now = clock.UtcNow;
        foreach (var seed in OperationsSeedCatalog.Jobs)
        {
            if (!orders.TryGetValue(seed.OrderNumber, out var order) || teams.Count < OperationsSeedCatalog.Teams.Count)
            {
                continue;
            }

            var date = WorkingDay(today.AddDays(seed.DayOffset), seed.DayOffset >= 0 ? 1 : -1);
            var team = teams[OperationsSeedCatalog.Teams[seed.TeamNumber - 1].Name];
            var firstDate = seed.MovedFromDays > 0 ? WorkingDay(date.AddDays(-seed.MovedFromDays), -1) : date;
            var created = Job.Create(new JobDraft(order.Id, team, seed.Kind, firstDate, seed.Window, seed.Address, seed.Notes));
            var job = created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad job seed {seed.Number}: {created.Error.Code}");
            if (firstDate != date)
            {
                // Part 24: a job put on an earlier day and moved here, so it counts as rescheduled and, when done, as late.
                Require(job.Update(new JobDraft(order.Id, team, seed.Kind, date, seed.Window, seed.Address, seed.Notes)), $"job {seed.Number} move");
            }

            if (seed.Status != JobStatus.Planned)
            {
                Require(job.ChangeStatus(seed.Status, seed.Status == JobStatus.Done ? KuwaitDays.StartOf(date).AddHours(14) < now ? KuwaitDays.StartOf(date).AddHours(14) : now : now), $"job {seed.Number}");
            }

            db.Jobs.Add(job);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedInspectionsAsync(Dictionary<int, (Guid Id, string No)> orders, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        foreach (var seed in OperationsSeedCatalog.Inspections)
        {
            if (!orders.TryGetValue(seed.OrderNumber, out var order))
            {
                continue;
            }

            var results = OperationsSeedCatalog.ItemsFor(seed.OrderNumber)
                .Select(code => new InspectionResultDraft(code, !seed.Failed.Contains(code), seed.Failed.Contains(code) ? "يحتاج معالجة" : null))
                .ToList();
            var draft = new InspectionDraft(order.Id, today.AddDays(-seed.DaysAgo), seed.Inspector, seed.Outcome, seed.Notes, results);
            var inspection = Inspection.Record(draft, InspectionRules.QualityStage, today);
            db.Inspections.Add(inspection.IsSuccess ? inspection.Value : throw new InvalidOperationException($"Bad inspection seed {seed.Number}: {inspection.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The nearest day that is not a Friday or a Saturday, searching in <paramref name="step"/> direction.</summary>
    private static DateOnly WorkingDay(DateOnly day, int step)
    {
        while (JobRules.IsWeekend(day))
        {
            day = day.AddDays(step);
        }

        return day;
    }

    /// <summary>The seed orders by their number (1..28): the order whose number ends with <c>-NNNNN</c> (the year is part of it).</summary>
    private async Task<Dictionary<int, (Guid Id, string No)>> OrdersAsync(CancellationToken cancellationToken)
    {
        var wanted = OperationsSeedCatalog.Jobs.Select(j => j.OrderNumber).Concat(OperationsSeedCatalog.Inspections.Select(i => i.OrderNumber)).Distinct().ToList();
        var orders = await db.Orders.AsNoTracking().Select(o => new { o.Id, o.No }).ToListAsync(cancellationToken);
        var result = new Dictionary<int, (Guid Id, string No)>();
        foreach (var n in wanted)
        {
            var suffix = "-" + n.ToString("00000", System.Globalization.CultureInfo.InvariantCulture);
            var found = orders.FirstOrDefault(o => o.No.EndsWith(suffix, StringComparison.Ordinal));
            if (found is not null)
            {
                result[n] = (found.Id, found.No);
            }
        }

        return result;
    }

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad operations seed ({what}): {result.Error.Code}");
        }
    }
}

public static class OperationsSeedingExtensions
{
    /// <summary>Seeds the stations always and the development teams, jobs and inspections (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedOperationsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OperationsSeeder>().SeedAsync(cancellationToken);
    }
}

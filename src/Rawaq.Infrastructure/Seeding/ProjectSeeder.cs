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
/// The data part 20 starts with (spec 20 section 7). Nothing is seeded always. Development only (<c>Seed:Demo=true</c>, while there is no contract project and no contractor terms): the first
/// seed contractor (c1) gets terms (8% discount, 10% retention, 30 days) and three fixed prices, and the project «برج السالمية» takes three of its seed orders as floors 1 to 3 (floor 1 invoiced and
/// partly paid, floor 2 invoiced, floor 3 not invoiced); the second contractor (c5) gets the project «فلل صباح السالم», handed over more than a year ago, with its invoiced orders, ready for the retention to be
/// released. The orders are the seed orders of part 06, linked and invoiced through the domain; no order is added, so the counts of part 06 stay. Needs the master data, catalog, CRM and orders seeds first.
/// </summary>
public sealed class ProjectSeeder(ApplicationDbContext db, IDbLocks locks, INumberAllocator numbers, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "projects:seed";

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
            if (!await db.ContractProjects.AnyAsync(token) && !await db.ContractorTerms.AnyAsync(token))
            {
                await SeedProjectsAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Project seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedProjectsAsync(CancellationToken cancellationToken)
    {
        var first = CrmSeedCatalog.CustomerId(1);
        var second = CrmSeedCatalog.CustomerId(5);
        var names = CatalogSeedCatalog.Products.Take(3).Select(p => p.NameEn).ToList();
        var products = await db.Products.AsNoTracking().Where(p => names.Contains(p.NameEn)).ToListAsync(cancellationToken);
        if (products.Count < names.Count || await db.Customers.CountAsync(c => c.Id == first || c.Id == second, cancellationToken) < 2)
        {
            return;
        }

        var now = clock.UtcNow;
        var today = clock.Today;

        // c1: the terms and three fixed prices a little under the catalogue price.
        db.ContractorTerms.Add(ContractorTerms.Create(first, new ContractorTermsDraft(8m, 10m, 30, "عميل جملة: خصم 8% وحجز 10%")).Value);
        db.Set<ContractorPrice>().AddRange(names.Select(n =>
        {
            var product = products.Single(p => p.NameEn == n);
            return new ContractorPrice(first, product.Id, decimal.Round(product.Price * 0.9m, 3, MidpointRounding.AwayFromZero), now, null);
        }));

        var tower = await NewProjectAsync(
            first, "برج السالمية", "السالمية، قطعة 4", 10m, today.AddDays(60), cancellationToken);
        var villas = await NewProjectAsync(
            second, "فلل صباح السالم", "صباح السالم، قطعة 6", 5m, null, cancellationToken);
        // The second project was handed over 400 days ago: its retention (12 months) is due.
        var handedOver = villas.Handover(today.AddDays(-400), today, now, null);
        if (handedOver.IsFailure)
        {
            throw new InvalidOperationException($"Bad project seed: {handedOver.Error.Code}");
        }

        await db.SaveChangesAsync(cancellationToken);

        await LinkAsync(first, tower.Id, ["الطابق 1", "الطابق 2", "الطابق 3"], invoiced: 2, payFirst: true, cancellationToken);
        await LinkAsync(second, villas.Id, ["الفيلا A", "الفيلا B"], invoiced: 2, payFirst: false, cancellationToken);
    }

    private async Task<ContractProject> NewProjectAsync(Guid customerId, string name, string site, decimal retention, DateOnly? expected, CancellationToken cancellationToken)
    {
        var year = clock.Today.Year;
        var no = ContractProject.FormatNo(year, await numbers.NextAsync("project", (short)year, cancellationToken));
        var project = ContractProject.Create(no, new ProjectDraft(customerId, name, site, retention, ContractProject.DefaultRetentionMonths, expected, null));
        if (project.IsFailure)
        {
            throw new InvalidOperationException($"Bad project seed: {project.Error.Code}");
        }

        db.ContractProjects.Add(project.Value);
        return project.Value;
    }

    /// <summary>Takes up to <paramref name="phases"/> live orders of the customer as the phases of the project, invoices the first <paramref name="invoiced"/> of them and, if asked, adds a part payment to the first.</summary>
    private async Task LinkAsync(Guid customerId, Guid projectId, string[] phases, int invoiced, bool payFirst, CancellationToken cancellationToken)
    {
        var orders = await db.Orders.Where(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled && o.ProjectId == null)
            .OrderBy(o => o.OrderDate).ThenBy(o => o.No).Take(phases.Length).ToListAsync(cancellationToken);
        var now = clock.UtcNow;
        var today = clock.Today;
        var year = today.Year;
        for (var i = 0; i < orders.Count; i++)
        {
            var order = orders[i];
            if (i < invoiced && order.InvoiceNo is null && order.CanIssueInvoice().IsSuccess)
            {
                var invoiceNo = Order.FormatInvoiceNo(year, await numbers.NextAsync("invoice", (short)year, cancellationToken));
                if (order.IssueInvoice(invoiceNo, now, null, out _).IsFailure)
                {
                    throw new InvalidOperationException("Bad project seed: the invoice was refused.");
                }
            }

            if (i == 0 && payFirst && order.Paid == 0 && order.Total > 0)
            {
                var receipt = OrderPayment.FormatReceiptNo(year, await numbers.NextAsync("receipt", (short)year, cancellationToken));
                var amount = decimal.Round(order.Total * 0.4m, 3, MidpointRounding.AwayFromZero);
                if (order.AddPayment(receipt, amount, today, PaymentMethod.Transfer, null, today, now, null).IsFailure)
                {
                    throw new InvalidOperationException("Bad project seed: the payment was refused.");
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // The link is raw SQL after the domain saves (a raw update moves the row version the tracked orders carry).
        for (var i = 0; i < orders.Count; i++)
        {
            var (id, phase) = (orders[i].Id, phases[i]);
            await db.Database.ExecuteSqlAsync($"UPDATE sales.orders SET project_id = {projectId}, phase = {phase} WHERE id = {id}", cancellationToken);
        }

        db.ChangeTracker.Clear();
    }
}

public static class ProjectSeedingExtensions
{
    /// <summary>Seeds the development contractor terms and projects (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedProjectsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ProjectSeeder>().SeedAsync(cancellationToken);
    }
}

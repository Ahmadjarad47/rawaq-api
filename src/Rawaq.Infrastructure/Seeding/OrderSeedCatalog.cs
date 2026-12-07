using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One line of a seed order: the product by its position in <see cref="CatalogSeedCatalog.Products"/> (0..9), the quantity and the colour code.</summary>
public sealed record OrderItemSeed(int ProductIndex, int Qty, string Color);

/// <summary>One payment of a seed order; <c>DayOffset</c> is days from today (negative is the past).</summary>
public sealed record OrderPaymentSeed(decimal Amount, int DayOffset, PaymentMethod Method);

/// <summary>
/// One development order, ported from the front end <c>seedOrders()</c>. <c>Number</c> is 1..28, <c>CustomerNumber</c> 1..12 (c1..c12), the offsets are
/// days from today (the order date is negative), <c>Status</c>/<c>Stage</c> are the final state of the story.
/// </summary>
public sealed record OrderSeed(
    int Number,
    int CustomerNumber,
    string Site,
    int OrderDayOffset,
    int DueDayOffset,
    IReadOnlyList<OrderItemSeed> Items,
    OrderStatus Status,
    int Stage,
    IReadOnlyList<OrderPaymentSeed> Payments);

/// <summary>
/// The development orders of part 06 (spec 06 section 6): the 28 orders of the front end generator (<c>rng(7)</c>, the same linear congruential
/// sequence and the same order of draws), tied to the active seed customers (c1..c11) and the seed products. Twelve are completed, thirteen in
/// progress (two of them overdue) and three pending; the last seven are the "loaded factory" at the front of the pipeline.
/// </summary>
public static class OrderSeedCatalog
{
    public const int Count = 28;

    private static readonly string[] Sites =
        ["فيلا القرين", "برج السالمية", "مجمع الري", "شاليه الخيران", "مدرسة الجهراء", "عمارة حولي", "فيلا مشرف", "مستشفى الأحمدي", "مكاتب شرق", "قسائم صباح السالم"];

    private static readonly PaymentMethod[] Methods = [PaymentMethod.Cash, PaymentMethod.Knet, PaymentMethod.Transfer, PaymentMethod.Cheque];

    /// <summary>The seed customers an order may belong to: the active ones (c1..c11).</summary>
    private static readonly int[] ActiveCustomers = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];

    public static IReadOnlyList<OrderSeed> Orders { get; } = Generate();

    private static List<OrderSeed> Generate()
    {
        var rng = new Rng(7);
        var products = CatalogSeedCatalog.Products;
        var orders = new List<OrderSeed>();

        for (var n = 1; n <= Count; n++)
        {
            var created = -(int)Math.Floor(rng.Next() * 75) - 1;
            var lead = 12 + (int)Math.Floor(rng.Next() * 18);
            var itemCount = 1 + (int)Math.Floor(rng.Next() * 3);
            var items = new List<OrderItemSeed>();
            for (var i = 0; i < itemCount; i++)
            {
                var productIndex = (int)Math.Floor(rng.Next() * products.Count);
                var qty = 1 + (int)Math.Floor(rng.Next() * 14);
                var colors = products[productIndex].Colors;
                items.Add(new OrderItemSeed(productIndex, qty, colors[(int)Math.Floor(rng.Next() * colors.Length)]));
            }

            var total = Total(items);
            var age = -created;
            var stage = Math.Min(5, (int)Math.Floor((double)age / (lead + 6) * 6 + rng.Next() * 1.2));
            var cancelled = rng.Next() < 0.06;
            var status = cancelled ? OrderStatus.Cancelled : stage >= 5 ? OrderStatus.Completed : stage == 0 ? OrderStatus.Pending : OrderStatus.InProgress;
            var paidFraction = status == OrderStatus.Completed
                ? (rng.Next() < 0.85 ? 1.0 : 0.6)
                : rng.Next() < 0.25 ? 0.0 : 0.3 + rng.Next() * 0.5;
            var payments = new List<OrderPaymentSeed>();
            if (paidFraction > 0 && !cancelled)
            {
                payments.Add(new OrderPaymentSeed(Share(total, paidFraction), created + 2, Methods[(int)Math.Floor(rng.Next() * 4)]));
            }

            var customer = ActiveCustomers[(int)Math.Floor(rng.Next() * ActiveCustomers.Length)];
            var site = Sites[(int)Math.Floor(rng.Next() * Sites.Length)];
            orders.Add(new OrderSeed(n, customer, site, created, created + lead, items, status, cancelled ? 0 : status == OrderStatus.Completed ? 5 : stage, payments));
        }

        // The recent orders at the front of the pipeline, so the demo shows a loaded factory; the first two are late.
        for (var i = 0; i < 7; i++)
        {
            var index = Count - 7 + i;
            var o = orders[index];
            var age = 1 + (i % 4);
            var lead = 12 + (i * 3 % 9);
            var stage = i % 3 == 2 ? 1 : 0;
            var items = o.Items.Select(it => it with { Qty = 2 + ((i * 3) + it.Qty) % 5 }).ToList();
            var total = Total(items);
            var orderDay = -age;
            var dueDay = -age + lead;
            if (i < 2)
            {
                orderDay = -22 + (i * 4);
                dueDay = -4 + (i * 3);
                stage = 1;
            }

            var payments = i % 2 == 0 ? [new OrderPaymentSeed(Share(total, 0.3), -age, PaymentMethod.Transfer)] : new List<OrderPaymentSeed>();
            orders[index] = o with
            {
                OrderDayOffset = orderDay,
                DueDayOffset = dueDay,
                Items = items,
                Stage = stage,
                Status = stage == 0 ? OrderStatus.Pending : OrderStatus.InProgress,
                Payments = payments,
            };
        }

        return orders;
    }

    /// <summary>The total of the lines at the catalog prices (what the database will hold, the seed products carry these prices).</summary>
    public static decimal Total(IEnumerable<OrderItemSeed> items) => items.Sum(i => i.Qty * CatalogSeedCatalog.Products[i.ProductIndex].Price);

    private static decimal Share(decimal total, double fraction) =>
        fraction >= 1.0 ? total : decimal.Round((decimal)((double)total * fraction), 3, MidpointRounding.AwayFromZero);

    /// <summary>The front end <c>rng(seed)</c>: <c>seed = (seed * 1664525 + 1013904223) mod 2^32</c>, the next value is <c>seed / 2^32</c>.</summary>
    private sealed class Rng(long seed)
    {
        public double Next()
        {
            seed = ((seed * 1664525L) + 1013904223L) % 4294967296L;
            return seed / 4294967296.0;
        }
    }
}

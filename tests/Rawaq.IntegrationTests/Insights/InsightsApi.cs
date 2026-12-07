using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>One order read straight from the database, with its lines and payments (what the front end <c>Order</c> held in memory).</summary>
public sealed record OrderData(Guid Id, string No, Guid CustomerId, string Status, int Stage, DateOnly OrderDate, DateOnly DueDate, decimal Total, decimal Paid, int Doors, List<ItemData> Items, List<PaymentData> Payments)
{
    public bool Active => Status is "pending" or "in-progress";

    public bool Cancelled => Status == "cancelled";
}

public sealed record ItemData(Guid ProductId, int Qty, decimal UnitPrice);

public sealed record PaymentData(DateOnly PaidOn, decimal Amount);

public sealed record ProfitRowData(string Key, long Qty, double Revenue, double Cost);

/// <summary>
/// An independent port of the front end functions the reports replace (<c>accounting.ts</c>, <c>order.ts</c>, <c>dashboard.charts.ts</c>), working on doubles over rows read from the
/// database: the expected values of the scenarios come from here, never from the code under test.
/// </summary>
public static class InsightsApi
{
    public const string Base = "/api/v1/insights";

    public static string Today() => IdentityApi.KuwaitToday();

    public static DateOnly TodayDate() => DateOnly.ParseExact(Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url} gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    public static void Near(double expected, JsonElement actual, string what = "") =>
        Assert.True(Math.Abs(expected - actual.GetDouble()) < 0.0011, $"{what}: expected {expected}, got {actual.GetDouble()}");

    public static void Near(double expected, double actual, string what = "") =>
        Assert.True(Math.Abs(expected - actual) < 0.0011, $"{what}: expected {expected}, got {actual}");

    public static void Near(double expected, decimal actual, string what = "") =>
        Assert.True(Math.Abs(expected - (double)actual) < 0.0011, $"{what}: expected {expected}, got {actual}");

    // ---------------------------------------------------------------- reading the data

    public static async Task<List<OrderData>> OrdersAsync(ApiFactory factory)
    {
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        var orders = new Dictionary<Guid, OrderData>();
        await using (var command = new NpgsqlCommand("SELECT id, order_no, customer_id, status, stage, order_date, due_date, total, paid, door_count FROM sales.orders", connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                orders[reader.GetGuid(0)] = new OrderData(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3), reader.GetInt16(4),
                    reader.GetFieldValue<DateOnly>(5), reader.GetFieldValue<DateOnly>(6), reader.GetDecimal(7), reader.GetDecimal(8), reader.GetInt32(9), [], []);
            }
        }

        await using (var command = new NpgsqlCommand("SELECT order_id, product_id, qty, unit_price FROM sales.order_items", connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                orders[reader.GetGuid(0)].Items.Add(new ItemData(reader.GetGuid(1), reader.GetInt32(2), reader.GetDecimal(3)));
            }
        }

        await using (var command = new NpgsqlCommand("SELECT order_id, paid_on, amount FROM sales.order_payments", connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                orders[reader.GetGuid(0)].Payments.Add(new PaymentData(reader.GetFieldValue<DateOnly>(1), reader.GetDecimal(2)));
            }
        }

        return [.. orders.Values];
    }

    /// <summary>The unit cost of each product that has a cost profile: <c>(material + labor) x (1 + overhead / 100)</c> (the front end <c>unitCost</c>).</summary>
    public static async Task<Dictionary<Guid, double>> UnitCostsAsync(ApiFactory factory)
    {
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT product_id, material_cost, labor_cost, overhead_pct FROM catalog.cost_profiles", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var costs = new Dictionary<Guid, double>();
        while (await reader.ReadAsync())
        {
            costs[reader.GetGuid(0)] = ((double)reader.GetDecimal(1) + (double)reader.GetDecimal(2)) * (1 + ((double)reader.GetDecimal(3) / 100));
        }

        return costs;
    }

    public static async Task<Dictionary<Guid, string>> ProductTypesAsync(ApiFactory factory)
    {
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT id, type FROM catalog.products", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var types = new Dictionary<Guid, string>();
        while (await reader.ReadAsync())
        {
            types[reader.GetGuid(0)] = reader.GetString(1);
        }

        return types;
    }

    // ---------------------------------------------------------------- the front end functions

    public static string StatusKey(OrderData o, DateOnly today) => o.Active && o.DueDate < today ? "overdue" : o.Status;

    public static Dictionary<string, int> StatusCounts(IEnumerable<OrderData> orders, DateOnly today)
    {
        var c = new Dictionary<string, int> { ["all"] = 0, ["pending"] = 0, ["in-progress"] = 0, ["completed"] = 0, ["cancelled"] = 0, ["overdue"] = 0 };
        foreach (var o in orders)
        {
            c["all"]++;
            c[StatusKey(o, today)]++;
        }

        return c;
    }

    public static int[] StageCounts(IEnumerable<OrderData> orders)
    {
        var c = new int[6];
        foreach (var o in orders.Where(o => o.Active))
        {
            c[Math.Clamp(o.Stage, 0, 5)]++;
        }

        return c;
    }

    public static List<OrderData> DueWithin(IEnumerable<OrderData> orders, int days, DateOnly today) =>
        [.. orders.Where(o => o.Active && o.DueDate >= today && o.DueDate <= today.AddDays(days)).OrderBy(o => o.DueDate).ThenBy(o => o.No, StringComparer.Ordinal)];

    public static List<OrderData> OverdueOrders(IEnumerable<OrderData> orders, DateOnly today) =>
        [.. orders.Where(o => o.Active && o.DueDate < today).OrderBy(o => o.DueDate).ThenBy(o => o.No, StringComparer.Ordinal)];

    /// <summary>The front end <c>profitStats</c>.</summary>
    public static (double Revenue, double Cost, double Profit, double MarginPct, int Costed, int Missing) ProfitStats(IEnumerable<OrderData> orders, Dictionary<Guid, double> costs)
    {
        double revenue = 0, cost = 0;
        int n = 0, miss = 0;
        foreach (var o in orders.Where(o => !o.Cancelled))
        {
            if (o.Items.Any(i => !costs.ContainsKey(i.ProductId)))
            {
                miss++;
                continue;
            }

            revenue += (double)o.Total;
            cost += o.Items.Sum(i => i.Qty * costs[i.ProductId]);
            n++;
        }

        var profit = revenue - cost;
        return (revenue, cost, profit, revenue != 0 ? profit / revenue * 100 : 0, n, miss);
    }

    /// <summary>The front end <c>groupProfit</c>: lines whose product has a cost, by the key, best revenue first.</summary>
    public static List<ProfitRowData> GroupProfit(IEnumerable<OrderData> orders, Dictionary<Guid, double> costs, Func<OrderData, ItemData, string?> keyOf)
    {
        var map = new Dictionary<string, ProfitRowData>();
        foreach (var o in orders.Where(o => !o.Cancelled))
        {
            foreach (var i in o.Items)
            {
                var key = keyOf(o, i);
                if (!costs.TryGetValue(i.ProductId, out var cost) || key is null)
                {
                    continue;
                }

                var row = map.GetValueOrDefault(key) ?? new ProfitRowData(key, 0, 0, 0);
                map[key] = row with { Qty = row.Qty + i.Qty, Revenue = row.Revenue + (i.Qty * (double)i.UnitPrice), Cost = row.Cost + (i.Qty * cost) };
            }
        }

        return [.. map.Values.OrderByDescending(r => r.Revenue)];
    }

    /// <summary>The front end <c>receivablesAging</c> (age from the order date): customer to (b30, b60, b90, total), biggest total first.</summary>
    public static List<(Guid Customer, double B30, double B60, double B90, double Total)> Aging(IEnumerable<OrderData> orders, DateOnly today)
    {
        var map = new Dictionary<Guid, (double B30, double B60, double B90, double Total)>();
        foreach (var o in orders)
        {
            var due = (double)(o.Total - o.Paid);
            if (o.Cancelled || due < 0.0005)
            {
                continue;
            }

            var row = map.GetValueOrDefault(o.CustomerId);
            var age = Math.Max(0, today.DayNumber - o.OrderDate.DayNumber);
            row = age <= 30 ? (row.B30 + due, row.B60, row.B90, row.Total + due) : age <= 60 ? (row.B30, row.B60 + due, row.B90, row.Total + due) : (row.B30, row.B60, row.B90 + due, row.Total + due);
            map[o.CustomerId] = row;
        }

        return [.. map.OrderByDescending(p => p.Value.Total).Select(p => (p.Key, p.Value.B30, p.Value.B60, p.Value.B90, p.Value.Total))];
    }

    /// <summary>The front end <c>monthlyRevenue</c> (<c>dashboard.charts.ts</c>).</summary>
    public static List<(string Month, double Sales, double Collected)> MonthlyRevenue(IEnumerable<OrderData> orders, string end, int n)
    {
        int y = int.Parse(end[..4], CultureInfo.InvariantCulture), m = int.Parse(end[5..7], CultureInfo.InvariantCulture);
        var months = new List<string>();
        for (var i = 0; i < n; i++)
        {
            months.Insert(0, $"{y}-{m:00}");
            if (--m == 0)
            {
                m = 12;
                y--;
            }
        }

        var index = months.Select((month, i) => (month, i)).ToDictionary(x => x.month, x => x.i);
        var sales = new double[n];
        var collected = new double[n];
        foreach (var o in orders.Where(o => !o.Cancelled))
        {
            if (index.TryGetValue(o.OrderDate.ToString("yyyy-MM", CultureInfo.InvariantCulture), out var i))
            {
                sales[i] += (double)o.Total;
            }

            foreach (var p in o.Payments)
            {
                if (index.TryGetValue(p.PaidOn.ToString("yyyy-MM", CultureInfo.InvariantCulture), out var j))
                {
                    collected[j] += (double)p.Amount;
                }
            }
        }

        return [.. months.Select((month, i) => (month, Math.Round(sales[i], 3), Math.Round(collected[i], 3)))];
    }

    /// <summary>Moves an order back in time (order date, and the due date if it would precede it) straight in the database, and drops the report caches.</summary>
    public static async Task SetOrderDateAsync(ApiFactory factory, Guid id, DateOnly orderDate)
    {
        await factory.ExecuteAsync($"UPDATE sales.orders SET order_date = '{orderDate:yyyy-MM-dd}', due_date = GREATEST(due_date, '{orderDate:yyyy-MM-dd}') WHERE id = '{id}'");
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["orders", "reports", "eta"]);
    }

    public sealed record StockRow(Guid Id, string Name, decimal Qty, decimal MinQty, bool Active);

    /// <summary>Every stock item through the API (the front end list the alerts were computed from).</summary>
    public static async Task<List<StockRow>> StockAsync(HttpClient owner) =>
        [.. (await GetAsync(owner, "/api/v1/stock?pageSize=200")).GetProperty("items").EnumerateArray()
            .Select(i => new StockRow(i.GetProperty("id").GetGuid(), i.GetProperty("name").GetString()!, i.GetProperty("qty").GetDecimal(), i.GetProperty("minQty").GetDecimal(), i.GetProperty("active").GetBoolean()))];

    /// <summary>An order of one line (qty 1, <paramref name="total"/> in all, the plain PVC door) for customer <paramref name="customer"/>.</summary>
    public static async Task<JsonElement> NewOrderAsync(HttpClient owner, ProductRefs products, decimal total, int customer = 1) =>
        await OrdersApi.CreateSimpleAsync(owner, products, total, customer);
}

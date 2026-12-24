using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 R1 to R5 and S8.2 to S8.4, S8.20: the production load and queue against the front end <c>production.ts</c>, the working days from the settings, late orders and the cache.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProductionTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    private static readonly int[] DefaultDays = [0, 1, 2, 3, 4];

    // An independent port of the front end production.ts (doubles, JavaScript rounding), to compare the API with the numbers the screen computed on the same day.
    private static DateOnly Today() => DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsWork(DateOnly d, int[] days) => days.Contains((int)d.DayOfWeek);

    private static DateOnly FirstWork(DateOnly d, int[] days)
    {
        for (var i = 0; i < 7 && !IsWork(d, days); i++)
        {
            d = d.AddDays(1);
        }

        return d;
    }

    private static DateOnly AddWork(DateOnly d, int n, int[] days)
    {
        while (n > 0)
        {
            d = d.AddDays(1);
            if (IsWork(d, days))
            {
                n--;
            }
        }

        return d;
    }

    private sealed record FloorRow(Guid Id, string No, int Doors, DateOnly Due, int Stage);

    private async Task<List<FloorRow>> FloorAsync()
    {
        await using var connection = new Npgsql.NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand("SELECT id, order_no, door_count, due_date, stage FROM sales.orders WHERE status IN ('pending','in-progress') AND stage IN (0, 1)", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<FloorRow>();
        while (await reader.ReadAsync())
        {
            rows.Add(new FloorRow(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), DateOnly.FromDateTime(reader.GetDateTime(3)), reader.GetInt16(4)));
        }

        return rows;
    }

    private static (DateOnly Start, DateOnly Eta, int Late)[] ExpectedQueue(List<FloorRow> orders, int capacity, DateOnly today, int[] days, out List<FloorRow> sorted)
    {
        sorted = [.. orders.OrderBy(o => o.Due).ThenBy(o => o.No, StringComparer.Ordinal)];
        var first = FirstWork(today, days);
        var cumulative = 0;
        var result = new List<(DateOnly, DateOnly, int)>();
        foreach (var o in sorted)
        {
            var startDay = capacity > 0 ? (int)Math.Floor((double)cumulative / capacity) : 0;
            cumulative += o.Doors;
            var endDay = capacity > 0 ? Math.Max(0, (int)Math.Ceiling((double)cumulative / capacity) - 1) : 0;
            var start = startDay == 0 ? first : AddWork(first, startDay, days);
            var eta = endDay == 0 ? first : AddWork(first, endDay, days);
            result.Add((start, eta, Math.Max(0, eta.DayNumber - o.Due.DayNumber)));
        }

        return [.. result];
    }

    private static Dictionary<DateOnly, double> ExpectedPlanned(List<FloorRow> orders, DateOnly today, int[] days)
    {
        var planned = new Dictionary<DateOnly, double>();
        orders = [.. orders.OrderBy(x => x.Due).ThenBy(x => x.No, StringComparer.Ordinal)];
        foreach (var o in orders)
        {
            var start = FirstWork(today, days);
            var span = new List<DateOnly> { start };
            if (o.Due > start)
            {
                var n = Math.Min(120, o.Due.DayNumber - start.DayNumber);
                var d = start;
                for (var i = 0; i < n; i++)
                {
                    d = AddWork(d, 1, days);
                    if (d > o.Due)
                    {
                        break;
                    }

                    span.Add(d);
                }
            }

            foreach (var d in span)
            {
                planned[d] = planned.GetValueOrDefault(d) + ((double)o.Doors / span.Count);
            }
        }

        return planned;
    }

    [Fact]
    public async Task S8_2_the_queue_on_the_seed_equals_the_front_end_queue_eta_of_the_same_day()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var floor = await FloorAsync();
        Assert.True(floor.Count >= 7);

        var queue = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");
        var rows = queue.GetProperty("rows").EnumerateArray().ToList();
        var expected = ExpectedQueue(floor, 12, Today(), DefaultDays, out var sorted);

        Assert.Equal(12, queue.GetProperty("capacity").GetInt32());
        Assert.Equal(FirstWork(Today(), DefaultDays).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), queue.GetProperty("firstWorkDay").GetString());
        Assert.Equal(sorted.Select(o => o.No), rows.Select(r => r.GetProperty("orderNo").GetString()));
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            Assert.Equal(sorted[i].Id, row.GetProperty("orderId").GetGuid());
            Assert.Equal(sorted[i].Doors, row.GetProperty("doors").GetInt32());
            Assert.Equal(sorted[i].Due.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), row.GetProperty("dueDate").GetString());
            Assert.Equal(expected[i].Start.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), row.GetProperty("startDate").GetString());
            Assert.Equal(expected[i].Eta.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), row.GetProperty("etaDate").GetString());
            Assert.Equal(expected[i].Late, row.GetProperty("lateByDays").GetInt32());
            Assert.Equal(sorted[i].Stage * 20, row.GetProperty("progress").GetInt32());
            Assert.Equal(sorted[i].Stage, row.GetProperty("stage").GetInt32());
            Assert.False(string.IsNullOrEmpty(row.GetProperty("customerName").GetString()));
        }
    }

    [Fact]
    public async Task The_load_equals_the_front_end_station_load_for_every_station_and_day()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var floor = await FloorAsync();

        var load = await OperationsApi.GetAsync(owner, "/api/v1/production/load");
        var planned = ExpectedPlanned(floor, Today(), DefaultDays);
        var days = load.GetProperty("days").EnumerateArray().Select(d => DateOnly.ParseExact(d.GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(14, days.Count);
        Assert.Equal(FirstWork(Today(), DefaultDays), days[0]);
        Assert.All(days, d => Assert.True(IsWork(d, DefaultDays)));
        Assert.Equal(days.Order(), days);
        Assert.Equal(4, load.GetProperty("stations").GetArrayLength());
        foreach (var station in load.GetProperty("stations").EnumerateArray())
        {
            var capacity = station.GetProperty("station").GetProperty("doorsPerDay").GetInt32();
            var cells = station.GetProperty("days").EnumerateArray().ToList();
            Assert.Equal(14, cells.Count);
            for (var i = 0; i < cells.Count; i++)
            {
                var p = Math.Floor((planned.GetValueOrDefault(days[i]) * 10) + 0.5) / 10;
                Assert.Equal(days[i].ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), cells[i].GetProperty("date").GetString());
                Assert.Equal(Math.Round((decimal)p, 1), cells[i].GetProperty("planned").GetDecimal());
                Assert.Equal(capacity, cells[i].GetProperty("capacity").GetInt32());
                Assert.Equal(p > capacity, cells[i].GetProperty("over").GetBoolean());
                Assert.Equal(Math.Min(100, (int)Math.Floor((p / capacity * 100) + 0.5)), cells[i].GetProperty("pct").GetInt32());
            }
        }

        // The seed has late orders, so the first day carries a load above the capacity of the slowest station.
        Assert.Contains(load.GetProperty("stations").EnumerateArray(), s => s.GetProperty("days")[0].GetProperty("over").GetBoolean());
    }

    [Fact]
    public async Task S8_3_a_shorter_working_week_in_the_settings_drops_Thursday_and_the_cache_follows()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var before = await OperationsApi.GetAsync(owner, "/api/v1/production/load?days=14");
        var queueBefore = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");
        var etag = await MasterDataApi.SettingsEtagAsync(owner);

        var changed = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", etag, new { workingDays = new[] { 0, 1, 2, 3 }, hoursPerDay = 8 });
        try
        {
            var after = await OperationsApi.GetAsync(owner, "/api/v1/production/load?days=14");
            var queueAfter = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");

            DayOfWeek[] Weekdays(JsonElement load) => [.. load.GetProperty("days").EnumerateArray().Select(d => DateOnly.ParseExact(d.GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).DayOfWeek)];

            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            Assert.Contains(DayOfWeek.Thursday, Weekdays(before));
            Assert.DoesNotContain(DayOfWeek.Thursday, Weekdays(after));
            Assert.Equal(14, after.GetProperty("days").GetArrayLength());
            var expected = ExpectedQueue(await FloorAsync(), 12, Today(), [0, 1, 2, 3], out var sorted);
            var rows = queueAfter.GetProperty("rows").EnumerateArray().ToList();
            Assert.Equal(expected.Select(e => e.Eta.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), rows.Select(r => r.GetProperty("etaDate").GetString()));
            Assert.All(rows, r => Assert.NotEqual(DayOfWeek.Thursday, DateOnly.ParseExact(r.GetProperty("etaDate").GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).DayOfWeek));
            Assert.NotEqual(queueBefore.GetProperty("rows").ToString(), queueAfter.GetProperty("rows").ToString());
            Assert.Equal(sorted.Count, rows.Count);
        }
        finally
        {
            await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/production", await MasterDataApi.SettingsEtagAsync(owner), new { workingDays = DefaultDays, hoursPerDay = 8 });
        }
    }

    [Fact]
    public async Task S8_4_a_late_order_has_all_its_doors_on_the_first_day_of_the_load()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        await factory.ExecuteAsync("UPDATE sales.orders SET status = 'cancelled' WHERE status IN ('pending', 'in-progress')");
        var (id, _) = await OperationsApi.OrderAtStageAsync(owner, products, 1);
        await factory.ExecuteAsync($"UPDATE sales.orders SET order_date = current_date - 20, due_date = current_date - 3 WHERE id = '{id}'");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["orders", "stations"]);
        var doors = (int)await factory.CountAsync($"SELECT door_count FROM sales.orders WHERE id = '{id}'");

        var load = await OperationsApi.GetAsync(owner, "/api/v1/production/load?days=5");
        var queue = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");

        Assert.Equal(2, doors);
        foreach (var station in load.GetProperty("stations").EnumerateArray())
        {
            var cells = station.GetProperty("days").EnumerateArray().ToList();
            Assert.Equal((decimal)doors, cells[0].GetProperty("planned").GetDecimal());
            Assert.All(cells.Skip(1), c => Assert.Equal(0m, c.GetProperty("planned").GetDecimal()));
        }

        var row = Assert.Single(queue.GetProperty("rows").EnumerateArray());
        Assert.Equal(id, row.GetProperty("orderId").GetGuid());
        Assert.True(row.GetProperty("lateByDays").GetInt32() >= 3);
        Assert.Equal(queue.GetProperty("firstWorkDay").GetString(), row.GetProperty("startDate").GetString());
    }

    [Fact]
    public async Task S8_20_the_queue_is_cached_and_a_stage_change_in_the_orders_part_shows_in_the_next_read()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var first = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");

        var queries = factory.Sql.Count;
        var cached = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");
        var cachedQueries = factory.Sql.Count - queries;
        var firstRow = first.GetProperty("rows")[0];
        var order = await OrdersApi.GetAsync(owner, firstRow.GetProperty("orderId").GetGuid());
        var moved = await OrdersApi.StageAsync(owner, firstRow.GetProperty("orderId").GetGuid(), OrdersApi.Etag(order), 2);
        var after = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");

        Assert.Equal(first.ToString(), cached.ToString());
        Assert.Equal(0, cachedQueries);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(first.GetProperty("rows").GetArrayLength() - 1, after.GetProperty("rows").GetArrayLength());
        Assert.DoesNotContain(after.GetProperty("rows").EnumerateArray(), r => r.GetProperty("orderId").GetGuid() == firstRow.GetProperty("orderId").GetGuid());
    }

    [Fact]
    public async Task The_number_of_days_is_between_1_and_60_and_the_load_has_exactly_that_many_work_days()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/production/load?days=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/production/load?days=61")).StatusCode);
        var sixty = await OperationsApi.GetAsync(owner, "/api/v1/production/load?days=60");
        var one = await OperationsApi.GetAsync(owner, "/api/v1/production/load?days=1");
        var fromFriday = await OperationsApi.GetAsync(owner, $"/api/v1/production/load?from={OperationsApi.Friday()}&days=3");

        Assert.Equal(60, sixty.GetProperty("days").GetArrayLength());
        Assert.Equal(1, one.GetProperty("days").GetArrayLength());
        Assert.Equal(DayOfWeek.Sunday, DateOnly.ParseExact(fromFriday.GetProperty("days")[0].GetString()!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).DayOfWeek);
    }

    [Fact]
    public async Task The_load_and_the_queue_need_production_view()
    {
        var nobody = Guid.CreateVersion7();
        var viewer = Guid.CreateVersion7();
        factory.Permissions.Grant(nobody, "quality.view");
        factory.Permissions.Grant(viewer, "production.view");
        using var withoutIt = factory.ClientFor(nobody);
        using var withIt = factory.ClientFor(viewer);

        Assert.Equal(HttpStatusCode.Forbidden, (await withoutIt.GetAsync("/api/v1/production/load")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await withoutIt.GetAsync("/api/v1/production/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await withIt.GetAsync("/api/v1/production/load")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await withIt.GetAsync("/api/v1/production/queue")).StatusCode);
    }
}

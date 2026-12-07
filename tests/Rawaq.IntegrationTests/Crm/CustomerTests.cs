using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>S4.1 to S4.10: creating, validating, types, search, phone matching, protected delete, concurrency, statistics and the cache.</summary>
[Collection(ApiCollection.Name)]
public sealed class CustomerTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => factory.ResetMasterDataAsync();

    private Task DropCacheAsync() => factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["customers"]);

    /// <summary>A bare order row for the customer (no lines): enough for the usage counter and the statistics, which read only the stored totals.</summary>
    private Task InsertOrderAsync(Guid customerId, string no, decimal total, decimal paid, string status = "pending") => factory.ExecuteAsync($"""
        INSERT INTO sales.orders (id, order_no, customer_id, site, status, stage, order_date, due_date, total, paid, door_count, stage_changed_at, created_at)
        VALUES (gen_random_uuid(), '{no}', '{customerId}', 'موقع', '{status}', 0, current_date, current_date, {total.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {paid.ToString(System.Globalization.CultureInfo.InvariantCulture)}, 1, now(), now());
        """);

    [Fact]
    public async Task S4_1_a_valid_customer_is_201_with_etag_location_audit_activity_and_an_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "customers.view");
        using var viewer = factory.ClientFor(viewerId);
        await using var stream = await SseClient.ConnectAsync(viewer);

        var response = await owner.PostAsJsonAsync("/api/v1/customers", CrmApi.NewCustomer("شركة النور", "contractor", "+965 2200 3300", "info@noor.example", "حولي", notes: "ملاحظة"));
        var customer = await response.Content.ReadFromJsonAsync<JsonElement>();
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/customers/{CrmApi.IdOf(customer)}", response.Headers.Location!.ToString());
        Assert.Equal(CrmApi.Etag(customer), response.Headers.ETag!.ToString());
        Assert.Equal("active", customer.GetProperty("status").GetString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'crm.customers' AND action = 'customer.insert'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'customer' AND text LIKE '%شركة النور%' AND topic = 'customers'"));
        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("customers", change.Json.GetProperty("topic").GetString());
        Assert.Equal("created", change.Json.GetProperty("action").GetString());
        Assert.Equal(CrmApi.IdOf(customer).ToString(), change.Json.GetProperty("id").GetString());
    }

    [Fact]
    public async Task S4_2_no_name_a_short_phone_and_a_bad_email_are_400_with_an_arabic_error_per_field()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.PostAsJsonAsync("/api/v1/customers", CrmApi.NewCustomer(name: "", phone: "12-34", email: "x@y"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Validation", problem.GetProperty("code").GetString());
        var errors = problem.GetProperty("errors");
        Assert.Contains("اسم العميل", errors.GetProperty("name")[0].GetString());
        Assert.Contains("7 أرقام", errors.GetProperty("phone")[0].GetString());
        Assert.Contains("البريد", errors.GetProperty("email")[0].GetString());
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM crm.customers"));
    }

    [Fact]
    public async Task S4_3_unknown_and_inactive_types_are_422_but_an_old_customer_keeps_its_type_when_it_was_switched_off_later()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var showroom = await MasterDataApi.LookupAsync(owner, "customer-type", "showroom");
        Assert.Equal(HttpStatusCode.OK, (await MasterDataApi.UpdateLookupAsync(owner, showroom, ("active", false))).StatusCode);

        var unknown = await owner.PostAsJsonAsync("/api/v1/customers", CrmApi.NewCustomer(type: "alien"));
        var inactive = await owner.PostAsJsonAsync("/api/v1/customers", CrmApi.NewCustomer(type: "showroom"));
        var old = await CrmApi.CustomerByNameAsync(owner, "معرض النخيل للأبواب");
        var kept = await CrmApi.UpdateCustomerAsync(owner, old, ("city", "الجهراء"));
        var moved = await CrmApi.UpdateCustomerAsync(owner, await CrmApi.CustomerByNameAsync(owner, "فهد محمد العجمي"), ("type", "showroom"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Customer.TypeUnknown", await IdentityApi.CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        Assert.Equal("Customer.TypeInactive", await IdentityApi.CodeAsync(inactive));
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal("Customer.TypeInactive", await IdentityApi.CodeAsync(moved));
    }

    [Theory]
    [InlineData("الخليج", "شركة الخليج للمقاولات")]
    [InlineData("اسامه", "أسامة الشمري")]
    [InlineData("9912", "فهد محمد العجمي")]
    [InlineData("الجهراء", "شركة البناء الحديث")]
    [InlineData("gulf-contracting", "شركة الخليج للمقاولات")]
    public async Task S4_4_the_text_search_finds_by_name_with_arabic_normalisation_by_phone_by_city_and_by_email(string q, string expected)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("أسامة الشمري", phone: "+965 5000 7777"));

        var found = await CrmApi.CustomersAsync(owner, $"q={Uri.EscapeDataString(q)}&pageSize=200");

        Assert.Contains(expected, found.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task S4_4_a_one_letter_query_is_ignored_and_wildcards_in_the_text_are_literal()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("خصم 50% تجريبي"));

        var one = await CrmApi.CustomersAsync(owner, "q=ش");
        var wildcard = await CrmApi.CustomersAsync(owner, "q=%25%25");
        var literal = await CrmApi.CustomersAsync(owner, "q=50%25");
        var underscore = await CrmApi.CustomersAsync(owner, "q=5_");

        Assert.Equal(13, one.GetProperty("total").GetInt32());
        Assert.Equal(0, wildcard.GetProperty("total").GetInt32());
        Assert.Equal(1, literal.GetProperty("total").GetInt32());
        Assert.Equal(0, underscore.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S4_5_the_search_on_50000_customers_uses_the_trigram_indexes_not_a_sequential_scan()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("""
            INSERT INTO crm.customers (id, name, type, phone, city, email, status, created_at)
            SELECT gen_random_uuid(), 'عميل رقم ' || g, 'individual', '+965 5' || lpad(g::text, 7, '0'),
                   CASE WHEN g % 7 = 0 THEN 'حولي' ELSE 'الكويت' END, 'c' || g || '@mail.example', 'active', now()
            FROM generate_series(1, 50000) g;
            INSERT INTO crm.customers (id, name, type, phone, city, status, created_at)
                VALUES (gen_random_uuid(), 'مؤسسة الخليج الذهبي', 'contractor', '+965 2299 9912', 'الفحيحيل', 'active', now());
            """);

        // What autovacuum does in production: merge the pending entries of the GIN indexes and refresh the statistics.
        await factory.ExecuteAsync("VACUUM ANALYZE crm.customers");
        await DropCacheAsync();

        factory.Sql.Capture = true;
        var found = await CrmApi.CustomersAsync(owner, "q=" + Uri.EscapeDataString("خليج99") + "&pageSize=20");
        factory.Sql.Capture = false;
        Assert.Empty(found.GetProperty("items").EnumerateArray());

        // The statement the API really sent (both the count and the page contain the predicate), replayed with EXPLAIN.
        var sent = factory.Sql.Captured.Where(c => c.Text.Contains("name_search", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(sent);
        await using var connection = new NpgsqlConnection(factory.DatabaseConnectionString);
        await connection.OpenAsync();
        foreach (var (text, parameters) in sent)
        {
            await using var command = new NpgsqlCommand("EXPLAIN " + text, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            }

            var plan = new List<string>();
            await using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    plan.Add(reader.GetString(0));
                }
            }

            var all = string.Join('\n', plan);
            Assert.True(all.Contains("Bitmap", StringComparison.Ordinal), text + Environment.NewLine + all + Environment.NewLine + await factory.ScalarAsync("SELECT string_agg(indexdef, ' | ') FROM pg_indexes WHERE tablename = 'customers'"));
            Assert.DoesNotContain("Seq Scan on customers", all, StringComparison.Ordinal);
        }

        var single = await CrmApi.CustomersAsync(owner, "q=" + Uri.EscapeDataString("الذهبي"));
        Assert.Single(single.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task S4_6_a_phone_matches_with_or_without_the_country_code_and_the_active_customer_wins()
    {
        using var scope = factory.Services.CreateScope();
        var matcher = scope.ServiceProvider.GetRequiredService<ICustomerPhoneMatcher>();
        var fahad = CrmSeedCatalog.CustomerId(4);

        Assert.Equal(fahad, (await matcher.FindAsync("99123456", default))!.Id);
        Assert.Equal(fahad, (await matcher.FindAsync("0096599123456", default))!.Id);
        Assert.Equal(fahad, (await matcher.FindAsync("+965 9912-3456", default))!.Id);
        Assert.Null(await matcher.FindAsync("55555555", default));

        // Two customers share a switchboard; the older one is inactive, the newer is active: the active one is chosen.
        await factory.ExecuteAsync("""
            INSERT INTO crm.customers (id, name, type, phone, status, created_at) VALUES
              ('01900000-0000-7000-8000-00000000a001', 'قديم غير نشط', 'contractor', '+965 2111 0000', 'inactive', now() - interval '10 days'),
              ('01900000-0000-7000-8000-00000000a002', 'جديد نشط', 'contractor', '2111 0000', 'active', now());
            """);
        using var again = factory.Services.CreateScope();
        var match = await again.ServiceProvider.GetRequiredService<ICustomerPhoneMatcher>().FindAsync("21110000", default);
        Assert.Equal("جديد نشط", match!.Name);
    }

    [Fact]
    public async Task S4_7_a_customer_without_orders_is_deleted_and_one_with_orders_is_409_with_the_usage_and_the_advice_to_deactivate()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var free = await CrmApi.CreateCustomerAsync(owner);
        var busy = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("عميل عنده طلب"));

        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/customers/{CrmApi.IdOf(free)}", CrmApi.Etag(free));
        await InsertOrderAsync(CrmApi.IdOf(busy), "ORD-2026-90001", 100m, 0m);
        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/customers/{CrmApi.IdOf(busy)}", CrmApi.Etag(busy));
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Customer.InUse", problem.GetProperty("code").GetString());
        Assert.Equal("orders", problem.GetProperty("usage")[0].GetProperty("source").GetString());
        Assert.Equal(1, problem.GetProperty("usage")[0].GetProperty("n").GetInt32());
        Assert.Contains("عطّله", problem.GetProperty("detail").GetString());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.customers WHERE id = '{CrmApi.IdOf(busy)}'"));
    }

    [Fact]
    public async Task S4_8_two_updates_with_the_same_etag_the_second_is_412_and_no_if_match_is_428()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customer = await CrmApi.CreateCustomerAsync(owner);

        var first = await CrmApi.UpdateCustomerAsync(owner, customer, ("city", "الأحمدي"));
        var second = await CrmApi.UpdateCustomerAsync(owner, customer, ("city", "حولي"));
        var none = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/customers/{CrmApi.IdOf(customer)}", null, CrmApi.BodyOf(customer));
        var malformed = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/customers/{CrmApi.IdOf(customer)}", "abc", CrmApi.BodyOf(customer));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, second.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, none.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }

    [Fact]
    public async Task S4_9_the_list_sorts_by_outstanding_in_sql_and_the_statistics_match()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await factory.ExecuteAsync("TRUNCATE sales.orders CASCADE");
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(1), "ORD-2026-90001", 500m, 200m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(1), "ORD-2026-90002", 300m, 100m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(1), "ORD-2026-90003", 200m, 100m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(2), "ORD-2026-90004", 300m, 300m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(2), "ORD-2026-90005", 200m, 200m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(3), "ORD-2026-90006", 800m, 100m);
        await InsertOrderAsync(CrmSeedCatalog.CustomerId(4), "ORD-2026-90007", 999m, 0m, "cancelled");
        await DropCacheAsync();

        var list = await CrmApi.CustomersAsync(owner, "sort=-outstanding&pageSize=5");
        var names = list.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        var byOrders = await CrmApi.CustomersAsync(owner, "sort=-orders&pageSize=2");
        var stats = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/{CrmSeedCatalog.CustomerId(1)}/stats");

        Assert.Equal(["معرض النخيل للأبواب", "شركة الخليج للمقاولات"], names.Take(2));
        var first = list.GetProperty("items")[0];
        Assert.Equal(700m, first.GetProperty("outstanding").GetDecimal());
        Assert.Equal(800m, first.GetProperty("total").GetDecimal());
        Assert.Equal(100m, first.GetProperty("paid").GetDecimal());
        Assert.Equal(1, first.GetProperty("orders").GetInt32());
        Assert.Equal("شركة الخليج للمقاولات", byOrders.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal(3, stats.GetProperty("orders").GetInt32());
        Assert.Equal(600m, stats.GetProperty("outstanding").GetDecimal());
        var none = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/{CrmSeedCatalog.CustomerId(5)}/stats");
        Assert.Equal(0, none.GetProperty("orders").GetInt32());
    }

    [Fact]
    public async Task S4_10_the_cached_list_shows_a_change_at_once_here_and_on_another_instance()
    {
        await using var hostB = factory.CreateHost();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var ownerB = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: hostB);
        var customer = await CrmApi.CustomerByNameAsync(owner, "ورشة الإتقان");

        _ = await CrmApi.CustomersAsync(owner);
        _ = await CrmApi.CustomersAsync(ownerB);
        await Task.Delay(300);
        var update = await CrmApi.UpdateCustomerAsync(owner, customer, ("name", "ورشة الإتقان الجديدة"));
        await factory.DrainOutboxAsync();

        var onA = (await CrmApi.CustomersAsync(owner)).GetProperty("items").EnumerateArray().Select(c => c.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Contains("ورشة الإتقان الجديدة", onA);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var seenOnB = false;
        while (watch.Elapsed < TimeSpan.FromSeconds(3) && !seenOnB)
        {
            seenOnB = (await CrmApi.CustomersAsync(ownerB)).GetProperty("items").EnumerateArray().Any(c => c.GetProperty("name").GetString() == "ورشة الإتقان الجديدة");
            if (!seenOnB)
            {
                await Task.Delay(50);
            }
        }

        Assert.True(seenOnB);
    }

    [Fact]
    public async Task The_list_filters_by_type_and_status_and_the_options_list_has_only_active_customers_plus_the_chosen_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var inactiveId = CrmSeedCatalog.CustomerId(12);

        var developers = await CrmApi.CustomersAsync(owner, "type=developer");
        var inactive = await CrmApi.CustomersAsync(owner, "status=inactive");
        var active = await CrmApi.CustomersAsync(owner, "status=active");
        var options = await owner.GetFromJsonAsync<JsonElement>("/api/v1/customers/options?limit=50");
        var withChosen = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/options?q=zzz-nothing&includeId={inactiveId}");
        var badSort = await owner.GetAsync("/api/v1/customers?sort=phone");

        Assert.Equal(3, developers.GetProperty("total").GetInt32());
        Assert.Equal(1, inactive.GetProperty("total").GetInt32());
        Assert.Equal(11, active.GetProperty("total").GetInt32());
        Assert.Equal(11, options.GetArrayLength());
        Assert.DoesNotContain(inactiveId, options.EnumerateArray().Select(o => o.GetProperty("id").GetGuid()));
        Assert.Equal(["ورشة الإتقان"], withChosen.EnumerateArray().Select(o => o.GetProperty("name").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, badSort.StatusCode);
    }

    [Fact]
    public async Task The_export_is_csv_with_a_byte_order_mark_the_list_columns_and_escaped_quotes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("شركة \"الأمل\"", phone: "+965 2000 1000"));

        var response = await owner.GetAsync("/api/v1/customers/export?sort=name");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.StartsWith("\"name\",\"type\",\"phone\",\"email\",\"city\",\"status\",\"orders\",\"total\",\"paid\",\"outstanding\"", text, StringComparison.Ordinal);
        Assert.Contains("\"شركة \"\"الأمل\"\"\"", text, StringComparison.Ordinal);
        Assert.Matches(@"customers-\d{4}-\d{2}-\d{2}\.csv", response.Content.Headers.ContentDisposition!.FileName);
    }
}

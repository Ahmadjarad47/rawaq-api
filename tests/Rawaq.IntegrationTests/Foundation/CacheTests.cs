using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Behaviors;
using Rawaq.Domain.Common;
using Rawaq.IntegrationTests.Foundation.Probe;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.8 to S00.10: the two-level cache, tag invalidation after commit, the backplane and transaction rollback.</summary>
[Collection(ApiCollection.Name)]
public sealed class CacheTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S00_8_second_read_is_served_from_cache_and_a_write_is_visible_at_once_on_the_same_instance()
    {
        var bucket = Guid.NewGuid().ToString("N");
        using var client = factory.ClientFor(Guid.NewGuid());
        var id = await CreateAsync(client, "old");

        var first = await ListAsync(client, bucket);
        var second = await ListAsync(client, bucket);

        Assert.Equal(1, ProbeCounters.Runs(bucket));
        Assert.Equal("old", Assert.Single(first).Name);
        Assert.Equal("old", Assert.Single(second).Name);

        await RenameAsync(client, id, "new");
        var third = await ListAsync(client, bucket);

        Assert.Equal("new", Assert.Single(third).Name);
        Assert.Equal(2, ProbeCounters.Runs(bucket));
    }

    [Fact]
    public async Task S00_9_a_write_on_one_instance_evicts_the_other_instances_memory_cache_through_the_backplane()
    {
        var bucket = Guid.NewGuid().ToString("N");
        await using var hostB = factory.CreateHost();
        using var a = factory.ClientFor(Guid.NewGuid());
        using var b = factory.ClientFor(Guid.NewGuid(), hostB);
        var id = await CreateAsync(a, "old");

        Assert.Equal("old", Assert.Single(await ListAsync(a, bucket)).Name);
        Assert.Equal("old", Assert.Single(await ListAsync(b, bucket)).Name);
        await Task.Delay(300);

        await RenameAsync(a, id, "new");

        var watch = Stopwatch.StartNew();
        string? seenOnB = null;
        while (watch.Elapsed < TimeSpan.FromSeconds(1))
        {
            seenOnB = Assert.Single(await ListAsync(b, bucket)).Name;
            if (seenOnB == "new")
            {
                break;
            }

            await Task.Delay(50);
        }

        Assert.Equal("new", seenOnB);
    }

    [Fact]
    public async Task S00_10_a_command_that_fails_after_saving_leaves_no_row_no_outbox_no_audit_and_the_cache_intact()
    {
        var bucket = Guid.NewGuid().ToString("N");
        using var client = factory.ClientFor(Guid.NewGuid());
        await ListAsync(client, bucket);
        Assert.Equal(1, ProbeCounters.Runs(bucket));

        var failed = await client.PostAsJsonAsync("/api/v1/probe/items/fail", new { name = "ghost" });

        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Equal("Probe.Failed", (await failed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM test.probe_items"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM outbox.messages"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM public.audit_log"));

        await ListAsync(client, bucket);
        Assert.Equal(1, ProbeCounters.Runs(bucket));
    }

    [Fact]
    public async Task A_failed_query_result_is_returned_but_never_cached_and_never_replaced_by_a_stale_value()
    {
        var bucket = Guid.NewGuid().ToString("N");
        await using var scope = factory.Services.CreateAsyncScope();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        var behavior = new QueryCachingBehavior<ProbeListQuery, Result<ProbeList>>(cache);
        var query = new ProbeListQuery(bucket);
        var runs = 0;

        var ok = await behavior.Handle(query, (_, _) => { runs++; return ValueTask.FromResult(Result.Success(new ProbeList([], 0))); }, default);
        await cache.RemoveByTagAsync("products");
        var failed = await behavior.Handle(query, (_, _) => { runs++; return ValueTask.FromResult(Result.Failure<ProbeList>(Error.NotFound("Probe.NotFound", "غير موجود"))); }, default);
        var failedAgain = await behavior.Handle(query, (_, _) => { runs++; return ValueTask.FromResult(Result.Failure<ProbeList>(Error.NotFound("Probe.NotFound", "غير موجود"))); }, default);

        Assert.True(ok.IsSuccess);
        Assert.True(failed.IsFailure);
        Assert.True(failedAgain.IsFailure);
        Assert.Equal(3, runs);
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/probe/items", new { name, secret = "s" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task RenameAsync(HttpClient client, Guid id, string name)
    {
        var get = await client.GetAsync($"/api/v1/probe/items/{id}");
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/probe/items/{id}") { Content = JsonContent.Create(new { name }) };
        request.Headers.TryAddWithoutValidation("If-Match", get.Headers.ETag!.Tag);
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
    }

    private static async Task<List<ProbeItemDto>> ListAsync(HttpClient client, string bucket)
    {
        var list = await client.GetFromJsonAsync<ProbeList>($"/api/v1/probe/items?bucket={bucket}");
        return list!.Items;
    }
}

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Infrastructure.Catalog;
using Rawaq.Infrastructure.Files;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>
/// S28.16 and R16: the daily sweep of the catalogue media (decision 15). Each test has its own store folder (the shared test store holds the files of every earlier run, more than one sweep
/// may take) and a host whose clock the test moves; the files carry the real time they were written.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MediaSweepTests(ApiFactory factory) : IAsyncLifetime
{
    /// <summary>The advisory lock the sweep takes so only one API instance runs it.</summary>
    private const long SweepLockKey = 7_301_028;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawaq-sweep-" + Guid.NewGuid().ToString("N"));

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task S28_16_deleted_product_files_are_swept_after_24h_not_before()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var store = new LocalFileStore(_root);
        await using var host = Host(clock, store);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        var doomed = await NewProductAsync(owner, "Swept Media Door");
        var kept = await NewProductAsync(owner, "Kept Media Door");
        await MediaApi.UploadOkAsync(owner, doomed, FilesApi.Jpeg(1000, 800));
        await MediaApi.UploadOkAsync(owner, doomed, MediaApi.Glb(), kind: "model");
        await MediaApi.UploadOkAsync(owner, kept, FilesApi.Jpeg(1000, 800));

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{doomed}", await IdentityApi.EtagAsync(owner, $"/api/v1/products/{doomed}"));
        var sweeper = host.Services.GetRequiredService<CatalogMediaSweeper>();
        clock.Advance(TimeSpan.FromHours(23));
        var early = await sweeper.RunOnceAsync(CancellationToken.None);
        var keysAfterEarly = await KeysAsync(store, doomed);
        clock.Advance(TimeSpan.FromHours(2));
        var late = await sweeper.RunOnceAsync(CancellationToken.None);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{doomed}'"));
        Assert.Equal(new SweepResult(0, 0), early);
        Assert.Equal(5, keysAfterEarly.Count);
        Assert.Equal(new SweepResult(0, 5), late);
        Assert.Empty(await KeysAsync(store, doomed));

        // A live row keeps its files however old they are.
        Assert.Equal(4, (await KeysAsync(store, kept)).Count);
    }

    [Fact]
    public async Task S28_16_soft_deleted_31_days_purged_10_days_kept()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var store = new LocalFileStore(_root);
        await using var host = Host(clock, store);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        var productId = await NewProductAsync(owner, "Purged Media Door");
        var old = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        var recent = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        var model = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model"));
        foreach (var id in new[] { model, recent, old })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await DeleteMediaAsync(owner, productId, id)).StatusCode);
        }

        await factory.ExecuteAsync($"UPDATE catalog.product_media SET deleted_at = now() - interval '31 days' WHERE id IN ('{old}', '{model}')");
        await factory.ExecuteAsync($"UPDATE catalog.product_media SET deleted_at = now() - interval '10 days' WHERE id = '{recent}'");

        // A day on, the files are old enough for the orphan pass as well: only the soft-deleted row keeps the recent photo's files.
        clock.Advance(TimeSpan.FromHours(25));
        var result = await host.Services.GetRequiredService<CatalogMediaSweeper>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(new SweepResult(2, 0), result);
        Assert.Equal(recent.ToString(), await factory.ScalarAsync($"SELECT string_agg(id::text, ',') FROM catalog.product_media WHERE product_id = '{productId}'"));
        var keys = await KeysAsync(store, productId);
        Assert.Equal(4, keys.Count);
        Assert.All(keys, key => Assert.StartsWith($"catalog/{productId:N}/{recent:N}/", key, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_never_leaves_a_row_without_files()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var store = new SwitchableFileStore(new LocalFileStore(_root));
        await using var host = Host(clock, store);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        var productId = await NewProductAsync(owner, "Store Down Media Door");
        var photo = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteMediaAsync(owner, productId, photo)).StatusCode);
        await factory.ExecuteAsync($"UPDATE catalog.product_media SET deleted_at = now() - interval '31 days' WHERE id = '{photo}'");
        var rowsAtDelete = new List<long>();
        store.BeforeDelete = async key => rowsAtDelete.Add(await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE id = '{MediaIdOf(key)}'"));
        var sweeper = host.Services.GetRequiredService<CatalogMediaSweeper>();

        store.FailDeletes = true;
        var failed = await sweeper.RunOnceAsync(CancellationToken.None);
        var rowsAfterFailure = await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE id = '{photo}'");
        var keysAfterFailure = await KeysAsync(store, productId);
        store.FailDeletes = false;
        clock.Advance(TimeSpan.FromHours(25));
        var next = await sweeper.RunOnceAsync(CancellationToken.None);

        Assert.Equal(new SweepResult(1, 0), failed);
        Assert.Equal(0, rowsAfterFailure);
        Assert.Equal(4, keysAfterFailure.Count);
        Assert.Equal(new SweepResult(0, 4), next);
        Assert.Empty(await KeysAsync(store, productId));

        // Every delete (the four that failed, the four of the next run) came after the row was gone for good.
        Assert.Equal(8, rowsAtDelete.Count);
        Assert.All(rowsAtDelete, rows => Assert.Equal(0, rows));
    }

    [Fact]
    public async Task Second_instance_holding_the_lock_returns_zero()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var store = new LocalFileStore(_root);
        await using var host = Host(clock, store);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        var productId = await NewProductAsync(owner, "Locked Media Door");
        var photo = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteMediaAsync(owner, productId, photo)).StatusCode);
        await factory.ExecuteAsync($"UPDATE catalog.product_media SET deleted_at = now() - interval '31 days' WHERE id = '{photo}'");
        var sweeper = host.Services.GetRequiredService<CatalogMediaSweeper>();
        await using var otherInstance = new NpgsqlConnection(factory.DatabaseConnectionString);
        await otherInstance.OpenAsync();

        var taken = await LockAsync(otherInstance, "SELECT pg_try_advisory_lock($1)");
        var blocked = await sweeper.RunOnceAsync(CancellationToken.None);
        var rowsWhileBlocked = await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE id = '{photo}'");
        var keysWhileBlocked = await KeysAsync(store, productId);
        await LockAsync(otherInstance, "SELECT pg_advisory_unlock($1)");
        var free = await sweeper.RunOnceAsync(CancellationToken.None);

        Assert.True(taken);
        Assert.Equal(new SweepResult(0, 0), blocked);
        Assert.Equal(1, rowsWhileBlocked);
        Assert.Equal(4, keysWhileBlocked.Count);
        Assert.Equal(new SweepResult(1, 0), free);
        Assert.Empty(await KeysAsync(store, productId));
    }

    [Fact]
    public async Task A_key_not_shaped_as_product_and_media_ids_is_never_swept()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var store = new LocalFileStore(_root);
        await using var host = Host(clock, store);
        var orphan = $"catalog/{Guid.NewGuid():N}/{Guid.NewGuid():N}/480.webp";
        string[] strangers =
        [
            "catalog/readme.txt",
            $"catalog/{Guid.NewGuid():N}/480.webp",
            $"catalog/not-a-guid/{Guid.NewGuid():N}/480.webp",
            $"catalog/{Guid.NewGuid():N}/not-a-guid/480.webp",
        ];
        foreach (var key in strangers.Append(orphan))
        {
            await store.SaveAsync(key, new byte[] { 1 }, "image/webp", CancellationToken.None);
        }

        clock.Advance(TimeSpan.FromHours(25));
        var result = await host.Services.GetRequiredService<CatalogMediaSweeper>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(new SweepResult(0, 1), result);
        Assert.Equal(
            strangers.Order(StringComparer.Ordinal),
            (await store.ListAsync("catalog/", CancellationToken.None)).Select(o => o.Key).Order(StringComparer.Ordinal));
    }

    /// <summary>A second API instance on the test's own store folder, with a clock the test moves.</summary>
    private WebApplicationFactory<Program> Host(FakeTimeProvider clock, IFileStore store) =>
        factory.CreateHost(configure: builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IFileStore>();
            services.AddSingleton(store);
        }));

    private static async Task<Guid> NewProductAsync(HttpClient owner, string name) => CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, name));

    /// <summary>Soft-deletes a media with its current ETag (deleting the cover changes the others' versions).</summary>
    private static async Task<HttpResponseMessage> DeleteMediaAsync(HttpClient owner, Guid productId, Guid mediaId)
    {
        var item = (await MediaApi.ListAsync(owner, productId)).EnumerateArray().Single(i => MediaApi.IdOf(i) == mediaId);
        return await MediaApi.DeleteAsync(owner, productId, item);
    }

    private static async Task<IReadOnlyList<string>> KeysAsync(IFileStore store, Guid productId) =>
        [.. (await store.ListAsync($"catalog/{productId:N}/", CancellationToken.None)).Select(o => o.Key).Order(StringComparer.Ordinal)];

    /// <summary>The media id of a key <c>catalog/{productId}/{mediaId}/{variant}</c>.</summary>
    private static Guid MediaIdOf(string key) => Guid.ParseExact(key.Split('/')[2], "N");

    private static async Task<bool> LockAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Bigint, Value = SweepLockKey });
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}

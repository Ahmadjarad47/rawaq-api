using Rawaq.Infrastructure.Files;

namespace Rawaq.IntegrationTests.Files;

/// <summary>
/// S15.22: the local store writes under its root by the key, reads and deletes, and refuses a key that would leave the root. Spec 28 R16: its listing, as the sweep relies on it. No database.
/// </summary>
public sealed class LocalFileStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rawaq-store-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task S15_22_a_file_is_written_under_the_root_read_back_and_deleted()
    {
        var store = new LocalFileStore(_root);
        const string key = "order/2026/12/0193b6a0000070008000000000000001.jpg";

        await store.SaveAsync(key, new byte[] { 1, 2, 3 }, "image/jpeg", CancellationToken.None);
        await using (var read = await store.OpenReadAsync(key, CancellationToken.None))
        {
            using var copy = new MemoryStream();
            await read!.CopyToAsync(copy);
            Assert.Equal([1, 2, 3], copy.ToArray());
        }

        Assert.True(File.Exists(Path.Combine(_root, "order", "2026", "12", "0193b6a0000070008000000000000001.jpg")));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
        await store.DeleteAsync(key, CancellationToken.None);
        await store.DeleteAsync(key, CancellationToken.None);
        Assert.Null(await store.OpenReadAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task Listing_leaves_out_a_write_in_progress()
    {
        var store = new LocalFileStore(_root);
        await store.SaveAsync("catalog/a/1/480.webp", new byte[] { 1 }, "image/webp", CancellationToken.None);

        // What a save leaves while it writes: the key's path plus a random part and .tmp, moved in place once complete.
        await File.WriteAllBytesAsync(store.PathOf("catalog/a/1/960.webp") + "." + Guid.NewGuid().ToString("N") + ".tmp", [1, 2]);

        var listed = await store.ListAsync("catalog/", CancellationToken.None);

        Assert.Equal(["catalog/a/1/480.webp"], listed.Select(o => o.Key));
        Assert.Equal(1, listed[0].Size);
    }

    [Fact]
    public async Task Listing_a_prefix_that_ends_inside_a_name_matches_only_keys_that_start_with_it()
    {
        var store = new LocalFileStore(_root);
        foreach (var key in new[] { "catalog/a/1/480.webp", "catalog/a/12/480.webp", "catalog/a/2/480.webp", "catalog/a1/480.webp", "catalog/b/1/480.webp" })
        {
            await store.SaveAsync(key, new byte[] { 1 }, "image/webp", CancellationToken.None);
        }

        var listed = await store.ListAsync("catalog/a/1", CancellationToken.None);

        Assert.Equal(["catalog/a/1/480.webp", "catalog/a/12/480.webp"], listed.Select(o => o.Key).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("../outside.jpg")]
    [InlineData("order/../../outside.jpg")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\windows\\x.jpg")]
    [InlineData("Order/X.jpg")]
    [InlineData("")]
    public async Task S15_22_an_unsafe_key_is_refused(string key)
    {
        var store = new LocalFileStore(_root);

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(key, new byte[] { 1 }, "image/jpeg", CancellationToken.None));
    }
}

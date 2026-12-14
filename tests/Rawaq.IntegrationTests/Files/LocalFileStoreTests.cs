using Rawaq.Infrastructure.Files;

namespace Rawaq.IntegrationTests.Files;

/// <summary>S15.22: the local store writes under its root by the key, reads and deletes, and refuses a key that would leave the root. No database.</summary>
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

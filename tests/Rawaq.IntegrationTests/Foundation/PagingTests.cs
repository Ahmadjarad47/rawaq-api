using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.Application.Common.Pagination;
using Rawaq.IntegrationTests.Foundation.Probe;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.23: keyset paging and the page-size clamp.</summary>
[Collection(ApiCollection.Name)]
public sealed class PagingTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S00_23_two_pages_with_inserts_between_them_have_no_duplicate_and_no_loss_and_a_bad_cursor_is_400()
    {
        using var client = factory.ClientFor(Guid.NewGuid());

        // One save: every row has the same created_at, so the id tie-break is what keeps the order stable.
        (await client.PostAsync("/api/v1/probe/items/bulk?count=120", null)).EnsureSuccessStatusCode();
        var original = (await Ids(client, null, 200)).Items.Select(i => i.Id).ToHashSet();
        Assert.Equal(120, original.Count);

        var seen = new List<Guid>();
        var page1 = await Ids(client, null, 50);
        seen.AddRange(page1.Items.Select(i => i.Id));
        Assert.True(page1.HasMore);

        (await client.PostAsync("/api/v1/probe/items/bulk?count=5", null)).EnsureSuccessStatusCode();

        var cursor = page1.NextCursor;
        while (cursor is not null)
        {
            var next = await Ids(client, cursor, 50);
            seen.AddRange(next.Items.Select(i => i.Id));
            cursor = next.HasMore ? next.NextCursor : null;
        }

        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Equal(original.Count, seen.Count);
        Assert.True(original.SetEquals(seen));

        var bad = await client.GetAsync("/api/v1/probe/items/page?after=not-a-cursor");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Paging.InvalidCursor", (await bad.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public void A_page_size_above_200_is_clamped_not_rejected()
    {
        Assert.Equal(200, new PageRequest(1, 5000).Take);
        Assert.Equal(1, new PageRequest(1, 0).Take);
        Assert.Equal(0, new PageRequest(0, 50).Skip);
        Assert.Equal(100, new PageRequest(3, 50).Skip);
    }

    [Fact]
    public void A_cursor_round_trips_and_garbage_does_not_decode()
    {
        var at = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);
        var id = Guid.CreateVersion7();

        Assert.True(Cursor.TryDecode(Cursor.Encode(at, id), out var decodedAt, out var decodedId));
        Assert.Equal(at, decodedAt);
        Assert.Equal(id, decodedId);
        Assert.False(Cursor.TryDecode("###", out _, out _));
        Assert.False(Cursor.TryDecode("aGVsbG8", out _, out _));
    }

    private static async Task<CursorPage<ProbeItemDto>> Ids(HttpClient client, string? after, int limit)
    {
        var url = $"/api/v1/probe/items/page?limit={limit}" + (after is null ? string.Empty : $"&after={Uri.EscapeDataString(after)}");
        return (await client.GetFromJsonAsync<CursorPage<ProbeItemDto>>(url))!;
    }
}

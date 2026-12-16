using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Infrastructure.Files;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Reviews;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Files;

/// <summary>S15.15 to S15.18: a customer's photos from the public door page (on the live service request) and with a review (within a day of the submit), their limits, the bot trap and the rate limit.</summary>
[Collection(ApiCollection.Name)]
public sealed class PublicPhotoTests(ApiFactory factory) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await ReviewsApi.ResetAsync(factory);
        await FilesApi.ResetAsync(factory);
    }

    public Task DisposeAsync() => FilesApi.ResetAsync(factory);

    private async Task<(HttpClient Owner, string Token)> DoorAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, id);
        return (owner, await AftersalesApi.TokenOfAsync(factory, unit));
    }

    private static string DoorPhotos(string token) => $"/api/v1/public/doors/{token}/photos";

    [Fact]
    public async Task S15_15_after_a_public_request_five_photos_go_on_the_ticket_and_the_sixth_is_refused()
    {
        var (owner, token) = await DoorAsync();
        using var _ = owner;
        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.Created, (await AftersalesApi.PublicRequestAsync(visitor, token)).StatusCode);

        var counts = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            var response = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(64, 48, orientation: 3));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var body = await IdentityApi.JsonAsync(response);
            Assert.Equal(["count", "limit"], body.EnumerateObject().Select(p => p.Name));
            counts.Add(body.GetProperty("count").GetInt32());
        }

        var sixth = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(64, 48));
        var ticketId = Guid.Parse(await factory.ScalarAsync("SELECT id FROM aftersales.service_tickets ORDER BY created_at DESC LIMIT 1"));
        var photos = await FilesApi.ListAsync(owner, "service-ticket", ticketId);

        Assert.Equal([1, 2, 3, 4, 5], counts);
        Assert.Equal((HttpStatusCode.Conflict, "Attachment.LimitReached"), (sixth.StatusCode, await FilesApi.CodeOf(sixth)));
        Assert.Equal(5, photos.GetArrayLength());
        Assert.All(photos.EnumerateArray(), p =>
        {
            Assert.Equal("public", p.GetProperty("source").GetString());
            Assert.Equal(JsonValueKind.Null, p.GetProperty("uploadedBy").ValueKind);
        });
    }

    [Fact]
    public async Task S15_15_two_photos_sent_at_the_same_moment_never_pass_the_limit_together()
    {
        var (owner, token) = await DoorAsync();
        using var _ = owner;
        using var visitor = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.Created, (await AftersalesApi.PublicRequestAsync(visitor, token)).StatusCode);
        await FilesApi.SetAsync(factory, "public_photo_limit = 1");

        // Without serialisation both uploads would be past their count when the store lets their writes go together.
        var root = Path.Combine(Path.GetTempPath(), "rawaq-photo-race-" + Guid.NewGuid().ToString("N"));
        var store = new BarrierFileStore(new LocalFileStore(root), parties: 2, gated: _ => true);
        try
        {
            await using var host = factory.CreateHost(configure: b => b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IFileStore>();
                services.AddSingleton<IFileStore>(store);
            }));
            using var first = factory.CreateBareClient(host);
            using var second = factory.CreateBareClient(host);

            var responses = await Task.WhenAll(
                FilesApi.PublicUploadAsync(first, DoorPhotos(token), FilesApi.Jpeg(30, 20)),
                FilesApi.PublicUploadAsync(second, DoorPhotos(token), FilesApi.Jpeg(20, 30)));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
            var ticketId = Guid.Parse(await factory.ScalarAsync("SELECT id FROM aftersales.service_tickets ORDER BY created_at DESC LIMIT 1"));
            Assert.Equal(1, (await FilesApi.ListAsync(owner, "service-ticket", ticketId)).GetArrayLength());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task S15_16_no_live_request_a_wrong_token_the_limit_off_and_the_bot_trap()
    {
        var (owner, token) = await DoorAsync();
        using var _ = owner;
        using var visitor = factory.CreateBareClient();

        var noRequest = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(20, 20));
        var wrongToken = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(new string('a', 32)), FilesApi.Jpeg(20, 20));
        await AftersalesApi.PublicRequestAsync(visitor, token);
        var trapped = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(20, 20), website: "http://spam.example");
        await FilesApi.SetAsync(factory, "public_photo_limit = 0");
        var off = await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(20, 20));
        var limits = await visitor.GetFromJsonAsync<JsonElement>("/api/v1/public/files/limits");

        Assert.Equal((HttpStatusCode.Conflict, "Attachment.NoOpenRequest"), (noRequest.StatusCode, await FilesApi.CodeOf(noRequest)));
        Assert.Equal((HttpStatusCode.NotFound, "DoorUnit.NotFound"), (wrongToken.StatusCode, await FilesApi.CodeOf(wrongToken)));
        Assert.Equal(HttpStatusCode.NoContent, trapped.StatusCode);
        Assert.Equal((HttpStatusCode.Conflict, "Attachment.PublicUploadsOff"), (off.StatusCode, await FilesApi.CodeOf(off)));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM files.attachments"));
        Assert.Equal(0, limits.GetProperty("photoLimit").GetInt32());
        Assert.Equal(10L * 1024 * 1024, limits.GetProperty("maxPhotoBytes").GetInt64());
    }

    [Fact]
    public async Task S15_17_a_review_takes_photos_within_a_day_of_its_submit_only()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        using var visitor = factory.CreateBareClient();
        var (_, _, reviewId, token) = await ReviewsApi.RequestedAsync(factory, owner, products);
        var url = $"/api/v1/public/reviews/{token}/photos";

        var beforeSubmit = await FilesApi.PublicUploadAsync(visitor, url, FilesApi.Jpeg(20, 20));
        Assert.Equal(HttpStatusCode.OK, (await ReviewsApi.SubmitAsync(visitor, token)).StatusCode);
        var afterSubmit = await FilesApi.PublicUploadAsync(visitor, url, FilesApi.Jpeg(20, 20));
        await factory.ExecuteAsync($"UPDATE aftersales.reviews SET submitted_at = now() - interval '25 hours' WHERE id = '{reviewId}'");
        var late = await FilesApi.PublicUploadAsync(visitor, url, FilesApi.Jpeg(20, 20));
        var wrong = await FilesApi.PublicUploadAsync(visitor, $"/api/v1/public/reviews/{new string('b', 32)}/photos", FilesApi.Jpeg(20, 20));

        Assert.Equal((HttpStatusCode.Conflict, "Attachment.ReviewClosed"), (beforeSubmit.StatusCode, await FilesApi.CodeOf(beforeSubmit)));
        Assert.Equal(HttpStatusCode.Created, afterSubmit.StatusCode);
        Assert.Equal((HttpStatusCode.Conflict, "Attachment.ReviewClosed"), (late.StatusCode, await FilesApi.CodeOf(late)));
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);
        Assert.Equal(1, (await FilesApi.ListAsync(owner, "review", Guid.Parse(reviewId))).GetArrayLength());
    }

    [Fact]
    public async Task S15_18_the_eleventh_public_upload_in_a_minute_from_one_address_is_429()
    {
        var (owner, token) = await DoorAsync();
        using var _ = owner;
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:PublicWrite:Tokens", "10").UseSetting("RateLimiting:PublicWrite:PerMinute", "10"));
        using var visitor = factory.CreateBareClient(limited);
        var codes = new List<HttpStatusCode>();

        for (var i = 0; i < 11; i++)
        {
            codes.Add((await FilesApi.PublicUploadAsync(visitor, DoorPhotos(token), FilesApi.Jpeg(20, 20))).StatusCode);
        }

        Assert.All(codes.Take(10), c => Assert.Equal(HttpStatusCode.Conflict, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[10]);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Foundation.Probe;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Foundation;

/// <summary>S00.2 to S00.5, S00.7, S00.21, S00.22: health, error shape, validation, ETag, rate limit, compression.</summary>
[Collection(ApiCollection.Name)]
public sealed class HttpBasicsTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S00_2_health_is_200_with_all_checks_and_live_is_always_200()
    {
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        var live = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var body = await health.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        var names = body.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        Assert.Contains("postgresql", names);
        Assert.Contains("redis", names);
        Assert.Contains("outbox", names);
        Assert.Contains("files", names);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }

    [Fact]
    public async Task S00_2_redis_check_is_unhealthy_when_redis_is_unreachable()
    {
        await using var down = await StackExchange.Redis.ConnectionMultiplexer.ConnectAsync("localhost:1,abortConnect=false,connectTimeout=500");
        var check = new Rawaq.Infrastructure.Health.RedisHealthCheck(down);

        var result = await check.CheckHealthAsync(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext());

        Assert.Equal(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task S00_3_unknown_route_is_404_problem_json_in_arabic_with_trace_id()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("غير موجود", problem.GetProperty("title").GetString());
        Assert.Equal("General.NotFound", problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task S00_4_unexpected_error_is_500_in_arabic_without_stack_trace()
    {
        using var client = factory.ClientFor(Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/probe/boom");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var problem = JsonDocument.Parse(text).RootElement;
        Assert.Equal("General.Unexpected", problem.GetProperty("code").GetString());
        Assert.Equal("حدث خطأ غير متوقع. حاول مرة أخرى.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("secret internal detail", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" at ", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S00_5_validation_failure_is_400_with_an_arabic_message_per_field()
    {
        using var client = factory.ClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync("/api/v1/probe/validate", new { name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Validation", problem.GetProperty("code").GetString());
        var message = problem.GetProperty("errors").GetProperty("name")[0].GetString()!;
        Assert.Matches("[\u0600-\u06FF]", message);
    }

    [Fact]
    public async Task S00_7_stale_if_match_is_412_missing_is_428_and_malformed_is_400()
    {
        using var client = factory.ClientFor(Guid.NewGuid());
        var created = await client.PostAsJsonAsync("/api/v1/probe/items", new { name = "a", secret = "s" });
        var etag = created.Headers.ETag!.Tag;
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var first = await Put(client, id, "b", etag);
        var second = await Put(client, id, "c", etag);
        var missing = await Put(client, id, "d", null);
        var malformed = await Put(client, id, "e", "abc");
        var weak = await Put(client, id, "f", "W/" + first.Headers.ETag!.Tag);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, second.StatusCode);
        Assert.Equal("Concurrency.Stale", (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal("Concurrency.PreconditionRequired", (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("Concurrency.InvalidIfMatch", (await malformed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, weak.StatusCode);
        Assert.NotEqual(etag, first.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task S00_21_the_eleventh_login_attempt_in_a_minute_is_429_in_arabic_with_retry_after()
    {
        // The shared host allows plenty of sign-ins (tests log in all the time): this one has the production default of 10 a minute.
        await using var host = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:Login:PermitLimit", "10"));
        using var client = host.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/probe/login", null)).StatusCode);
        }

        var limited = await client.PostAsync("/api/v1/probe/login", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        var problem = await limited.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("RateLimit.Exceeded", problem.GetProperty("code").GetString());
        Assert.Equal("طلبات كثيرة، حاول لاحقاً", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task S00_22_public_get_is_brotli_compressed_and_a_matching_if_none_match_is_304()
    {
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/probe/public");
        request.Headers.Add("Accept-Encoding", "br");

        var first = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("br", first.Content.Headers.ContentEncoding);
        Assert.StartsWith("\"h-", first.Headers.ETag!.Tag, StringComparison.Ordinal);
        Assert.Equal("public, max-age=60, stale-while-revalidate=600", first.Headers.CacheControl!.ToString());

        var again = new HttpRequestMessage(HttpMethod.Get, "/api/v1/probe/public");
        again.Headers.Add("Accept-Encoding", "br");
        again.Headers.TryAddWithoutValidation("If-None-Match", first.Headers.ETag.Tag);
        var second = await client.SendAsync(again);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Empty(await second.Content.ReadAsByteArrayAsync());
    }

    private static async Task<HttpResponseMessage> Put(HttpClient client, Guid id, string name, string? ifMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/probe/items/{id}") { Content = JsonContent.Create(new { name }) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await client.SendAsync(request);
    }
}

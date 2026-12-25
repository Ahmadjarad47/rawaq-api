using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>What a login produced: the HTTP response, the access token from the body and the refresh token from the cookie.</summary>
public sealed record LoginResult(HttpResponseMessage Response, string? AccessToken, string? RefreshToken)
{
    public JsonElement Body { get; init; }
}

/// <summary>HTTP helpers so the identity scenarios read like the spec (login, If-Match writes, ids and versions).</summary>
public static class IdentityApi
{
    public const string OwnerEmail = "owner@rawaq.example";
    public const string StrongPassword = "Str0ng!Passw0rd";

    public static async Task<LoginResult> LoginAsync(HttpClient client, string email, string password = ApiFactory.DemoPassword, string? userAgent = null, string? code = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { email, password, code }) };
        if (userAgent is not null)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        }

        var response = await client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            return new LoginResult(response, null, null);
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new LoginResult(response, body.GetProperty("accessToken").GetString(), RefreshCookie(response)) { Body = body };
    }

    /// <summary>The value of the <c>rawaq_rt</c> cookie the response sets.</summary>
    public static string? RefreshCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Select(v => v.Split(';')[0]).Where(v => v.StartsWith("rawaq_rt=", StringComparison.Ordinal)).Select(v => v["rawaq_rt=".Length..]).FirstOrDefault()
            : null;

    public static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", $"rawaq_rt={refreshToken}");
        return await client.SendAsync(request);
    }

    /// <summary>A client carrying the given access token (no cookie handling).</summary>
    public static HttpClient WithToken(ApiFactory factory, string accessToken, Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>? host = null)
    {
        var client = factory.CreateBareClient(host);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await JsonAsync(response)).GetProperty("code").GetString()!;

    /// <summary>A write with <c>If-Match</c> (the ETag the client read).</summary>
    public static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string? etag, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    /// <summary>The ETag of a single-record GET.</summary>
    public static async Task<string> EtagAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return response.Headers.ETag!.ToString();
    }

    public static async Task<Guid> UserIdAsync(ApiFactory factory, string email) =>
        Guid.Parse(await factory.ScalarAsync($"SELECT id FROM identity.users WHERE email = '{email}' AND deleted_at IS NULL"));

    public static async Task<Guid> RoleIdAsync(ApiFactory factory, string code) =>
        Guid.Parse(await factory.ScalarAsync($"SELECT id FROM identity.roles WHERE code = '{code}'"));

    /// <summary>Sets one demo user exception through the API as the owner and returns the new ETag.</summary>
    public static async Task<string> SetOverrideAsync(HttpClient owner, Guid userId, string perm, string state)
    {
        var etag = await EtagAsync(owner, $"/api/v1/users/{userId}");
        var response = await SendAsync(owner, HttpMethod.Put, $"/api/v1/users/{userId}/permission-overrides", etag, new { perm, state });
        response.EnsureSuccessStatusCode();
        return response.Headers.ETag!.ToString();
    }

    /// <summary>The SHA-256 of a refresh token as a <c>bytea</c> literal, to find its row.</summary>
    public static string TokenHashLiteral(string refreshToken) =>
        $"decode('{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken))).ToLowerInvariant()}', 'hex')";

    /// <summary>Today in Kuwait (UTC+3).</summary>
    public static string KuwaitToday() => DateTimeOffset.UtcNow.AddHours(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}

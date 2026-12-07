using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>The contact book (spec 04 R6, R9, R11) and scenarios S4.14 and S4.15.</summary>
[Collection(ApiCollection.Name)]
public sealed class ContactTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetCrmAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_contact_is_created_read_updated_and_deleted_with_etags()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.PostAsJsonAsync("/api/v1/contacts", CrmApi.NewContact("سلمان", "+965 9111 2222", "مندوب", "شركة س"));
        var contact = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = CrmApi.IdOf(contact);
        var detail = await owner.GetAsync($"/api/v1/contacts/{id}");
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/contacts/{id}", "\"1\"", CrmApi.NewContact("سلمان 2", "+965 9111 2222"));
        var updated = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/contacts/{id}", CrmApi.Etag(contact), CrmApi.NewContact("سلمان 2", "+965 9111 2222", "مدير"));
        var etag = updated.Headers.ETag!.ToString();
        var noMatch = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/contacts/{id}", null);
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/contacts/{id}", etag);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/contacts/{id}", response.Headers.Location!.ToString());
        Assert.Equal(response.Headers.ETag, detail.Headers.ETag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("مدير", (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/contacts/{id}")).StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE entity = 'crm.contacts' AND action = 'contact.delete'"));
    }

    [Fact]
    public async Task R6_no_name_or_a_short_phone_is_400_per_field()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.PostAsJsonAsync("/api/v1/contacts", CrmApi.NewContact("", "123"));
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("phone", out _));
    }

    [Fact]
    public async Task The_list_is_by_name_and_the_search_finds_by_normalised_name_and_by_phone()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var all = await CrmApi.ContactsAsync(owner);
        var byName = await CrmApi.ContactsAsync(owner, "q=" + Uri.EscapeDataString("هدي"));
        var byPhone = await CrmApi.ContactsAsync(owner, "q=5522");

        Assert.Equal(5, all.GetProperty("total").GetInt32());
        var names = all.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToList();
        Assert.Equal([.. names.Order(StringComparer.Ordinal)], names);
        Assert.Equal("م. هدى الكندري", byName.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("ناصر السعيد", byPhone.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task S4_14_a_user_without_contacts_view_gets_403_and_no_contacts_event()
    {
        var deniedId = Guid.CreateVersion7();
        var allowedId = Guid.CreateVersion7();
        factory.Permissions.Grant(deniedId, "customers.view");
        factory.Permissions.Grant(allowedId, "contacts.view");
        using var denied = factory.ClientFor(deniedId);
        using var allowed = factory.ClientFor(allowedId);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await using var deniedStream = await SseClient.ConnectAsync(denied);
        await using var allowedStream = await SseClient.ConnectAsync(allowed);

        var forbidden = await denied.GetAsync("/api/v1/contacts");
        var created = await owner.PostAsJsonAsync("/api/v1/contacts", CrmApi.NewContact());
        await factory.DrainOutboxAsync();
        var seen = await allowedStream.NextOfTypeAsync("change");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("contacts", seen.Json.GetProperty("topic").GetString());
        await Assert.ThrowsAsync<TimeoutException>(() => deniedStream.NextOfTypeAsync("change", TimeSpan.FromMilliseconds(800)));
    }

    [Fact]
    public async Task S4_15_the_export_starts_with_a_byte_order_mark_and_escapes_quotes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await owner.PostAsJsonAsync("/api/v1/contacts", CrmApi.NewContact("أبو \"خالد\"", "+965 9000 3333", "مشرف, موقع", "شركة", "سطر1"));

        var response = await owner.GetAsync("/api/v1/contacts/export");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.StartsWith("\"name\",\"phone\",\"role\",\"company\",\"notes\"", text, StringComparison.Ordinal);
        Assert.Contains("\"أبو \"\"خالد\"\"\",\"'+965 9000 3333\",\"مشرف, موقع\"", text, StringComparison.Ordinal);
    }
}

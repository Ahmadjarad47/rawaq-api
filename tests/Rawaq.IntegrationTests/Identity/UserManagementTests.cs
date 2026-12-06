using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.11, S01.12, S01.15, S01.16, S01.19 and the user endpoints: list, detail, create, update, archive, status changes, export.</summary>
[Collection(ApiCollection.Name)]
public sealed class UserManagementTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> FahadWithAllUserPermissionsAsync(HttpClient owner)
    {
        var fahad = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        foreach (var perm in new[] { "users.create", "users.edit", "users.delete", "users.approve" })
        {
            await IdentityApi.SetOverrideAsync(owner, fahad, perm, "allow");
        }

        return await factory.SignedInClientAsync("fahad@rawaq.example");
    }

    private static object NewUser(string email, Guid roleId, bool invite = false) =>
        new { name = "مستخدم جديد", nameEn = "New User", email, phone = "+965 5000 0000", department = "الإدارة", jobTitle = "موظف", roleId, notes = "ملاحظة", invite };

    [Fact]
    public async Task S01_11_stopping_archiving_or_demoting_the_last_active_owner_is_refused_with_422()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var fahad = await FahadWithAllUserPermissionsAsync(owner);
        var ownerId = await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail);
        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{ownerId}");

        var suspend = await IdentityApi.SendAsync(fahad, HttpMethod.Post, $"/api/v1/users/{ownerId}/suspend", etag, new { reason = "x" });
        var delete = await IdentityApi.SendAsync(fahad, HttpMethod.Delete, $"/api/v1/users/{ownerId}", etag);
        var detail = await IdentityApi.JsonAsync(await fahad.GetAsync($"/api/v1/users/{ownerId}"));
        var demote = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{ownerId}", etag, new
        {
            name = detail.GetProperty("name").GetString(),
            email = detail.GetProperty("email").GetString(),
            roleId = await IdentityApi.RoleIdAsync(factory, "manager"),
        });

        foreach (var response in new[] { suspend, delete, demote })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("User.LastActiveOwner", await IdentityApi.CodeAsync(response));
        }

        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE id = '{ownerId}'"));
    }

    [Fact]
    public async Task S01_11_with_a_second_owner_one_can_be_demoted_and_two_owners_demoting_each_other_at_once_leave_one()
    {
        using var first = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var ownerRole = await IdentityApi.RoleIdAsync(factory, "owner");
        var managerRole = await IdentityApi.RoleIdAsync(factory, "manager");
        var created = await first.PostAsJsonAsync("/api/v1/users", NewUser("second.owner@rawaq.example", ownerRole));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await IdentityApi.JsonAsync(created);
        var temp = createdBody.GetProperty("tempPassword").GetString()!;
        var secondId = createdBody.GetProperty("user").GetProperty("id").GetGuid();
        using var secondBare = factory.CreateBareClient();
        var secondLogin = await IdentityApi.LoginAsync(secondBare, "second.owner@rawaq.example", temp);
        using var second = IdentityApi.WithToken(factory, secondLogin.AccessToken!);
        Assert.Equal(HttpStatusCode.NoContent, (await second.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = temp, newPassword = IdentityApi.StrongPassword })).StatusCode);
        var firstId = await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail);

        async Task<HttpResponseMessage> DemoteAsync(HttpClient actor, Guid target, string email)
        {
            var etag = await IdentityApi.EtagAsync(actor, $"/api/v1/users/{target}");
            var detail = await IdentityApi.JsonAsync(await actor.GetAsync($"/api/v1/users/{target}"));
            return await IdentityApi.SendAsync(actor, HttpMethod.Put, $"/api/v1/users/{target}", etag, new { name = detail.GetProperty("name").GetString(), email, roleId = managerRole });
        }

        var results = await Task.WhenAll(
            DemoteAsync(first, secondId, "second.owner@rawaq.example"),
            DemoteAsync(second, firstId, IdentityApi.OwnerEmail));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode != HttpStatusCode.OK);
        Assert.Equal(1, await factory.CountAsync(
            "SELECT count(*) FROM identity.users u JOIN identity.roles r ON r.id = u.role_id WHERE r.is_system AND u.status = 'active' AND u.deleted_at IS NULL"));
    }

    [Fact]
    public async Task S01_12_nobody_can_suspend_archive_or_re_role_themselves()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var fahad = await FahadWithAllUserPermissionsAsync(owner);
        var fahadId = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{fahadId}");
        var detail = await IdentityApi.JsonAsync(await fahad.GetAsync($"/api/v1/users/{fahadId}"));

        var suspend = await IdentityApi.SendAsync(fahad, HttpMethod.Post, $"/api/v1/users/{fahadId}/suspend", etag, new { reason = "x" });
        var delete = await IdentityApi.SendAsync(fahad, HttpMethod.Delete, $"/api/v1/users/{fahadId}", etag);
        var reRole = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{fahadId}", etag, new
        {
            name = detail.GetProperty("name").GetString(),
            email = detail.GetProperty("email").GetString(),
            roleId = await IdentityApi.RoleIdAsync(factory, "viewer"),
        });

        foreach (var response in new[] { suspend, delete, reRole })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("User.CannotTargetSelf", await IdentityApi.CodeAsync(response));
        }
    }

    [Fact]
    public async Task S01_15_a_duplicate_email_ignoring_case_is_409_and_the_email_of_an_archived_user_is_free_again()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewer = await IdentityApi.RoleIdAsync(factory, "viewer");

        var duplicate = await owner.PostAsJsonAsync("/api/v1/users", NewUser("FAHAD@Rawaq.Example", viewer));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("User.EmailTaken", await IdentityApi.CodeAsync(duplicate));

        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{dana}");
        Assert.Equal(HttpStatusCode.NoContent, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/users/{dana}", etag)).StatusCode);

        var reuse = await owner.PostAsJsonAsync("/api/v1/users", NewUser("dana@rawaq.example", viewer));
        Assert.Equal(HttpStatusCode.Created, reuse.StatusCode);
    }

    [Fact]
    public async Task S01_15_an_invalid_email_is_400_with_its_code_and_a_missing_name_is_a_field_error()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var viewer = await IdentityApi.RoleIdAsync(factory, "viewer");

        var badEmail = await owner.PostAsJsonAsync("/api/v1/users", NewUser("not-an-email", viewer));
        var noName = await owner.PostAsJsonAsync("/api/v1/users", new { name = "", email = "x@rawaq.example", roleId = viewer, invite = false });

        Assert.Equal(HttpStatusCode.BadRequest, badEmail.StatusCode);
        Assert.Equal("User.EmailInvalid", await IdentityApi.CodeAsync(badEmail));
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.True((await IdentityApi.JsonAsync(noName)).GetProperty("errors").TryGetProperty("name", out _));
    }

    [Fact]
    public async Task S01_16_reset_password_returns_a_policy_compliant_temporary_password_once_ends_every_session_and_stays_out_of_the_audit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        var nouraId = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{nouraId}");

        var reset = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{nouraId}/reset-password", etag);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var temp = (await IdentityApi.JsonAsync(reset)).GetProperty("tempPassword").GetString()!;
        Assert.Equal(12, temp.Length);
        Assert.Empty(Rawaq.Domain.Identity.PasswordPolicy.FailedRules(temp));
        Assert.Equal(HttpStatusCode.Unauthorized, (await noura.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.sessions WHERE user_id = '{nouraId}' AND revoked_at IS NULL"));

        var detail = await owner.GetStringAsync($"/api/v1/users/{nouraId}");
        Assert.DoesNotContain(temp, detail, StringComparison.Ordinal);
        Assert.Equal(0, await factory.CountAsync(
            $"SELECT count(*) FROM public.audit_log WHERE concat_ws(' ', details, target, before::text, after::text) LIKE '%{temp.Replace("'", "''", StringComparison.Ordinal)}%'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'password.reset'"));

        var login = await IdentityApi.LoginAsync(factory.CreateBareClient(), "noura@rawaq.example", temp);
        Assert.Equal(HttpStatusCode.OK, login.Response.StatusCode);
        Assert.True(login.Body.GetProperty("user").GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task S01_16_reset_password_unlocks_a_locked_account_and_clears_the_failures()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var turki = await IdentityApi.UserIdAsync(factory, "turki@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{turki}");

        var reset = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{turki}/reset-password", etag);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE id = '{turki}'"));
        Assert.Equal("0", await factory.ScalarAsync($"SELECT failed_logins FROM identity.users WHERE id = '{turki}'"));
        Assert.Equal("True", await factory.ScalarAsync($"SELECT must_change_password FROM identity.users WHERE id = '{turki}'"));
    }

    [Fact]
    public async Task S01_19_a_stale_etag_is_412_a_missing_one_428_a_malformed_one_400_and_an_exception_changes_the_version()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var url = $"/api/v1/users/{noura}";
        var detail = await IdentityApi.JsonAsync(await owner.GetAsync(url));
        var oldTag = await IdentityApi.EtagAsync(owner, url);
        var body = new
        {
            name = "نورة محدثة",
            nameEn = detail.GetProperty("nameEn").GetString(),
            email = detail.GetProperty("email").GetString(),
            phone = detail.GetProperty("phone").GetString(),
            department = detail.GetProperty("department").GetString(),
            jobTitle = detail.GetProperty("jobTitle").GetString(),
            roleId = detail.GetProperty("roleId").GetGuid(),
        };

        var newTag = await IdentityApi.SetOverrideAsync(owner, noura, "orders.delete", "allow");
        Assert.NotEqual(oldTag, newTag);

        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, oldTag, body);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.Stale", await IdentityApi.CodeAsync(stale));
        Assert.Equal((HttpStatusCode)428, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, null, body)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await IdentityApi.SendAsync(owner, HttpMethod.Put, url, "abc", body)).StatusCode);

        var ok = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, newTag, body);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.NotEqual(newTag, ok.Headers.ETag!.ToString());
        Assert.Equal("نورة محدثة", (await IdentityApi.JsonAsync(ok)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Creating_a_user_returns_201_with_etag_location_and_a_one_time_temporary_password_and_the_user_must_change_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");

        var created = await owner.PostAsJsonAsync("/api/v1/users", NewUser("  New.User@Rawaq.Example ", sales, invite: true));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.ETag);
        var body = await IdentityApi.JsonAsync(created);
        var user = body.GetProperty("user");
        Assert.Equal($"/api/v1/users/{user.GetProperty("id").GetGuid()}", created.Headers.Location!.OriginalString);
        Assert.Equal("new.user@rawaq.example", user.GetProperty("email").GetString());
        Assert.Equal("invited", user.GetProperty("status").GetString());
        Assert.True(user.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal("sales", user.GetProperty("roleCode").GetString());
        Assert.Equal(12, body.GetProperty("tempPassword").GetString()!.Length);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'user.create'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'user.invite'"));
    }

    [Fact]
    public async Task Updating_a_user_changes_the_fields_and_the_role_with_users_approve_and_audits_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        var url = $"/api/v1/users/{dana}";
        var etag = await IdentityApi.EtagAsync(owner, url);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, etag, new
        {
            name = "دانة الجديدة",
            nameEn = "Dana New",
            email = "Dana.New@Rawaq.Example",
            phone = "+965 1111 2222",
            department = "المبيعات",
            jobTitle = "مسؤولة",
            roleId = sales,
            notes = "تعديل",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await IdentityApi.JsonAsync(response);
        Assert.Equal("dana.new@rawaq.example", body.GetProperty("email").GetString());
        Assert.Equal("sales", body.GetProperty("roleCode").GetString());
        Assert.Equal("المبيعات", body.GetProperty("department").GetString());
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'user.update' AND category = 'security' AND details LIKE '%تغيير الدور%'"));
    }

    [Fact]
    public async Task Updating_to_an_email_another_user_has_is_409_and_to_an_unknown_role_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        var url = $"/api/v1/users/{dana}";
        var etag = await IdentityApi.EtagAsync(owner, url);
        var viewer = await IdentityApi.RoleIdAsync(factory, "viewer");

        var taken = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, etag, new { name = "x", email = "noura@rawaq.example", roleId = viewer });
        var noRole = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, etag, new { name = "x", email = "dana@rawaq.example", roleId = Guid.NewGuid() });

        Assert.Equal("User.EmailTaken", await IdentityApi.CodeAsync(taken));
        Assert.Equal(HttpStatusCode.NotFound, noRole.StatusCode);
        Assert.Equal("Role.NotFound", await IdentityApi.CodeAsync(noRole));
    }

    [Fact]
    public async Task Archiving_hides_the_user_ends_their_sessions_and_stops_them_signing_in()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var dana = await factory.SignedInClientAsync("dana@rawaq.example");
        var danaId = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{danaId}");

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/users/{danaId}", etag);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await dana.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/users/{danaId}")).StatusCode);
        var list = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?pageSize=200"));
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), u => u.GetProperty("email").GetString() == "dana@rawaq.example");
        Assert.Equal(HttpStatusCode.Unauthorized, (await IdentityApi.LoginAsync(factory.CreateBareClient(), "dana@rawaq.example")).Response.StatusCode);
        Assert.Equal("user-deleted", await factory.ScalarAsync($"SELECT revoke_reason FROM identity.sessions WHERE user_id = '{danaId}'"));
    }

    [Fact]
    public async Task Suspend_activate_unlock_and_the_two_flags_each_change_the_user_and_write_an_audit_row()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var url = $"/api/v1/users/{noura}";

        var suspended = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{url}/suspend", await IdentityApi.EtagAsync(owner, url), new { reason = "سبب الإيقاف" });
        Assert.Equal("suspended", (await IdentityApi.JsonAsync(suspended)).GetProperty("status").GetString());
        Assert.Equal("سبب الإيقاف", (await IdentityApi.JsonAsync(await owner.GetAsync(url))).GetProperty("statusReason").GetString());

        var again = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{url}/unlock", await IdentityApi.EtagAsync(owner, url));
        Assert.Equal("User.NotLocked", await IdentityApi.CodeAsync(again));

        var activated = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{url}/activate", await IdentityApi.EtagAsync(owner, url));
        Assert.Equal("active", (await IdentityApi.JsonAsync(activated)).GetProperty("status").GetString());
        var twice = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{url}/activate", await IdentityApi.EtagAsync(owner, url));
        Assert.Equal("User.AlreadyActive", await IdentityApi.CodeAsync(twice));

        var forced = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{url}/force-password-change", await IdentityApi.EtagAsync(owner, url), new { value = true });
        Assert.True((await IdentityApi.JsonAsync(forced)).GetProperty("mustChangePassword").GetBoolean());
        var mfa = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{url}/mfa", await IdentityApi.EtagAsync(owner, url), new { enabled = true });
        Assert.True((await IdentityApi.JsonAsync(mfa)).GetProperty("mfaEnabled").GetBoolean());

        foreach (var action in new[] { "user.suspend", "user.activate", "password.force", "mfa.enable" })
        {
            Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE action = '{action}' AND category = 'security'"));
        }
    }

    [Fact]
    public async Task Suspending_needs_a_reason_and_a_forced_change_blocks_the_user_until_they_change_the_password()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        var nouraId = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var url = $"/api/v1/users/{nouraId}";

        var noReason = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"{url}/suspend", await IdentityApi.EtagAsync(owner, url), new { reason = "" });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{url}/force-password-change", await IdentityApi.EtagAsync(owner, url), new { value = true });
        var blocked = await noura.GetAsync("/api/v1/probe/quotes");

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("Auth.PasswordChangeRequired", await IdentityApi.CodeAsync(blocked));
    }

    [Fact]
    public async Task The_users_list_filters_searches_sorts_and_pages_and_each_item_carries_its_version()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");

        var all = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users"));
        Assert.Equal(12, all.GetProperty("total").GetInt32());
        Assert.Equal(1, all.GetProperty("page").GetInt32());
        Assert.Equal(50, all.GetProperty("pageSize").GetInt32());
        Assert.True(all.GetProperty("items")[0].GetProperty("version").GetUInt32() > 0);

        var bySales = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/users?roleId={sales}&pageSize=200"));
        Assert.Equal(3, bySales.GetProperty("total").GetInt32());

        var locked = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?status=locked"));
        Assert.Equal("turki@rawaq.example", locked.GetProperty("items").EnumerateArray().Single().GetProperty("email").GetString());

        var byDepartment = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/users?department={Uri.EscapeDataString("التركيب")}"));
        Assert.Equal(2, byDepartment.GetProperty("total").GetInt32());

        var byName = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?q=kandari"));
        Assert.Equal("yousef@rawaq.example", byName.GetProperty("items").EnumerateArray().Single().GetProperty("email").GetString());

        var byPhone = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/users?q={Uri.EscapeDataString("965 9900 1004")}"));
        Assert.Equal("yousef@rawaq.example", byPhone.GetProperty("items").EnumerateArray().Single().GetProperty("email").GetString());

        var paged = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?pageSize=5&page=3"));
        Assert.Equal(2, paged.GetProperty("items").GetArrayLength());
        Assert.Equal(12, paged.GetProperty("total").GetInt32());

        var sortedDesc = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?sort=-createdAt&pageSize=200"));
        var created = sortedDesc.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("createdAt").GetDateTimeOffset()).ToList();
        Assert.Equal(created.OrderByDescending(c => c), created);

        var badSort = await owner.GetAsync("/api/v1/users?sort=password");
        Assert.Equal(HttpStatusCode.BadRequest, badSort.StatusCode);
        var badStatus = await owner.GetAsync("/api/v1/users?status=frozen");
        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
    }

    [Fact]
    public async Task The_departments_list_is_sorted_and_distinct()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var departments = (await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users/departments"))).EnumerateArray().Select(d => d.GetString()!).ToList();

        Assert.Equal(departments.Distinct().OrderBy(d => d, StringComparer.Ordinal), departments);
        Assert.Equal(6, departments.Count);
    }

    [Fact]
    public async Task The_users_export_is_a_utf8_csv_with_a_bom_arabic_headers_and_the_same_filters()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.GetAsync("/api/v1/users/export?status=locked");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("\"المستخدم\"", lines[0], StringComparison.Ordinal);
        Assert.Contains("turki@rawaq.example", lines[1], StringComparison.Ordinal);
        Assert.Contains("\"locked\"", lines[1], StringComparison.Ordinal);
        Assert.DoesNotContain("hash", string.Join(' ', lines), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_users_own_record_is_readable_without_users_view_and_the_user_detail_has_no_secrets()
    {
        using var yousef = await factory.SignedInClientAsync("yousef@rawaq.example");
        var id = await IdentityApi.UserIdAsync(factory, "yousef@rawaq.example");

        var response = await yousef.GetAsync($"/api/v1/users/{id}");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", text, StringComparison.OrdinalIgnoreCase);
        Assert.True(JsonDocument.Parse(text).RootElement.GetProperty("overrides").GetProperty("orders.delete").GetBoolean());
    }

    [Fact]
    public async Task Unknown_users_are_404_and_a_non_guid_id_is_a_404_route()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var missing = await owner.GetAsync($"/api/v1/users/{Guid.NewGuid()}");
        var route = await owner.GetAsync("/api/v1/users/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("User.NotFound", await IdentityApi.CodeAsync(missing));
        Assert.Equal(HttpStatusCode.NotFound, route.StatusCode);
    }

    [Fact]
    public async Task The_users_list_is_cached_until_a_user_changes_and_a_search_is_never_cached()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var first = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?pageSize=200"));
        Assert.Equal(12, first.GetProperty("total").GetInt32());

        // Behind the API's back: the cached list does not see it, a search does.
        await factory.ExecuteAsync("UPDATE identity.users SET name = 'تعديل مباشر' WHERE email = 'dana@rawaq.example'");
        var cached = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?pageSize=200"));
        var searched = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?q=dana"));
        Assert.DoesNotContain(cached.GetProperty("items").EnumerateArray(), u => u.GetProperty("name").GetString() == "تعديل مباشر");
        Assert.Equal("تعديل مباشر", searched.GetProperty("items").EnumerateArray().Single().GetProperty("name").GetString());

        // A change through the API evicts the tag: the next list is fresh.
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, noura, "orders.delete", "allow");
        var fresh = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/users?pageSize=200"));
        Assert.Contains(fresh.GetProperty("items").EnumerateArray(), u => u.GetProperty("name").GetString() == "تعديل مباشر");
    }
}

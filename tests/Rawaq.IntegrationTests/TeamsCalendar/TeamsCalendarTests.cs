using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using UglyToad.PdfPig;

namespace Rawaq.IntegrationTests.TeamsCalendar;

/// <summary>Spec 16 section 8: the teams with capacity and user links, the calendar, the holidays, the moves, the job card and the day sheet, the technician role and contract.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamsCalendarTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Bader = "bader@rawaq.example";
    private const string Noura = "noura@rawaq.example";

    public Task InitializeAsync() => TeamsCalendarApi.ResetAsync(factory);

    public Task DisposeAsync() => TeamsCalendarApi.ResetAsync(factory);

    private static int Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.NumberOfPages;
    }

    [Fact]
    public async Task S16_1_a_team_takes_a_capacity_and_a_member_linked_to_a_user_and_four_is_the_default()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var bader = await IdentityApi.UserIdAsync(factory, Bader);

        var team = await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق ج", "installation", [new { name = "بدر", userId = bader }, "سالم"], capacity: 3));
        var plain = await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق د", "delivery", ["خالد"]));
        var listed = (await OperationsApi.GetAsync(owner, OperationsApi.Teams)).EnumerateArray().Single(t => OperationsApi.IdOf(t) == OperationsApi.IdOf(team));

        Assert.Equal(3, team.GetProperty("capacity").GetInt32());
        Assert.Equal(4, plain.GetProperty("capacity").GetInt32());
        var first = team.GetProperty("memberDetails")[0];
        Assert.Equal(bader, first.GetProperty("userId").GetGuid());
        Assert.Equal("بدر الشمري", first.GetProperty("userName").GetString());
        Assert.Equal(JsonValueKind.Null, team.GetProperty("memberDetails")[1].GetProperty("userId").ValueKind);
        Assert.Equal(["بدر", "سالم"], team.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(bader, listed.GetProperty("memberDetails")[0].GetProperty("userId").GetGuid());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.team_members WHERE team_id = '{OperationsApi.IdOf(team)}' AND user_id = '{bader}'"));
    }

    [Fact]
    public async Task S16_2_plain_names_still_work_and_a_linked_member_without_a_name_takes_the_user_name()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, Noura);

        var team = await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق هـ", "delivery", ["خالد", new { name = "", userId = noura }]));
        var edited = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}", OperationsApi.Etag(team),
            new { name = "فريق هـ", kind = "delivery", members = new object[] { new { userId = noura } }, active = true });
        var after = await edited.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(["خالد", "نورة الرشيد"], team.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(["نورة الرشيد"], after.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(4, after.GetProperty("capacity").GetInt32());
    }

    [Fact]
    public async Task S16_3_an_unknown_user_a_user_twice_and_a_capacity_out_of_range_are_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var bader = await IdentityApi.UserIdAsync(factory, Bader);
        var before = await factory.CountAsync("SELECT count(*) FROM operations.teams");

        var unknown = await owner.PostAsJsonAsync(OperationsApi.Teams, TeamsCalendarApi.TeamBody("x", "delivery", [new { name = "أ", userId = Guid.NewGuid() }]));
        var twice = await owner.PostAsJsonAsync(OperationsApi.Teams, TeamsCalendarApi.TeamBody("x", "delivery", [new { name = "أ", userId = bader }, new { name = "ب", userId = bader }]));
        var zero = await owner.PostAsJsonAsync(OperationsApi.Teams, TeamsCalendarApi.TeamBody("x", "delivery", ["أ"], capacity: 0));
        var many = await owner.PostAsJsonAsync(OperationsApi.Teams, TeamsCalendarApi.TeamBody("x", "delivery", ["أ"], capacity: 21));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Team.UserNotFound", await OperationsApi.CodeOf(unknown));
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
        Assert.Equal("Team.UserDuplicate", await OperationsApi.CodeOf(twice));
        Assert.Equal("Team.CapacityInvalid", await OperationsApi.CodeOf(zero));
        Assert.Equal("Team.CapacityInvalid", await OperationsApi.CodeOf(many));
        Assert.Equal(before, await factory.CountAsync("SELECT count(*) FROM operations.teams"));
    }

    [Fact]
    public async Task S16_4_the_linkable_users_are_the_active_ones_with_their_teams_and_need_delivery_edit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = AftersalesApi.ClientWith(factory, "delivery.view");

        var users = (await OperationsApi.GetAsync(owner, "/api/v1/teams/linkable-users?q=rawaq.example")).EnumerateArray().ToList();
        var suspended = (await OperationsApi.GetAsync(owner, "/api/v1/teams/linkable-users?q=hamad")).EnumerateArray().ToList();
        var search = (await OperationsApi.GetAsync(owner, "/api/v1/teams/linkable-users?q=bader")).EnumerateArray().ToList();
        var forbidden = await viewer.GetAsync("/api/v1/teams/linkable-users");

        var bader = users.Single(u => u.GetProperty("email").GetString() == Bader);
        Assert.Contains(bader.GetProperty("teams").EnumerateArray(), t => t.GetProperty("nameEn").GetString() == "Installation team A");
        Assert.Equal("فني تركيب", bader.GetProperty("roleName").GetString());
        Assert.Empty(suspended);
        Assert.Equal(Bader, Assert.Single(search).GetProperty("email").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task S16_5_the_week_marks_friday_and_saturday_and_a_public_holiday()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sunday = TeamsCalendarApi.Sunday();
        var tuesday = sunday.AddDays(2);
        var created = await owner.PostAsJsonAsync(TeamsCalendarApi.Holidays, new { date = TeamsCalendarApi.Iso(tuesday), name = "عطلة", nameEn = "Holiday" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var calendar = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6));
        var days = calendar.GetProperty("days").EnumerateArray().ToList();

        Assert.Equal(7, days.Count);
        Assert.True(days[5].GetProperty("weekend").GetBoolean());
        Assert.True(days[6].GetProperty("weekend").GetBoolean());
        Assert.False(days[5].GetProperty("workDay").GetBoolean());
        Assert.True(days[0].GetProperty("workDay").GetBoolean());
        Assert.False(days[2].GetProperty("workDay").GetBoolean());
        Assert.Equal("عطلة", days[2].GetProperty("holiday").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, days[1].GetProperty("holiday").ValueKind);

        var current = await OperationsApi.GetAsync(owner, TeamsCalendarApi.Calendar);
        Assert.Equal(7, current.GetProperty("days").GetArrayLength());
        Assert.Equal(DayOfWeek.Sunday, DateOnly.Parse(current.GetProperty("from").GetString()!, System.Globalization.CultureInfo.InvariantCulture).DayOfWeek);
    }

    [Fact]
    public async Task S16_6_the_entries_are_the_jobs_of_the_period_and_the_filters_narrow_them()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var sunday = TeamsCalendarApi.Sunday();
        var teamA = await OperationsApi.TeamAsync(factory, "delivery");
        var teamB = await OperationsApi.TeamAsync(factory, "delivery", 1);
        var one = await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamA, sunday.AddDays(1));
        var two = await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamB, sunday.AddDays(2), "pm");
        Assert.Equal(HttpStatusCode.OK, (await OperationsApi.StatusAsync(owner, two, "on-the-way")).StatusCode);

        var all = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6));
        var byTeam = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6), $"&teamId={teamA}");
        var installation = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6), "&kind=installation");
        var onTheWay = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6), "&status=on-the-way");

        var entries = TeamsCalendarApi.Entries(all).ToList();
        Assert.Equal(2, entries.Count);
        var first = entries[0];
        Assert.Equal(OperationsApi.IdOf(one), OperationsApi.IdOf(first));
        Assert.Equal("job", first.GetProperty("type").GetString());
        Assert.Equal("delivery", first.GetProperty("kind").GetString());
        Assert.Equal(one.GetProperty("orderNo").GetString(), first.GetProperty("orderNo").GetString());
        Assert.Equal(2, first.GetProperty("doors").GetInt32());
        Assert.Equal(one.GetProperty("version").GetUInt32(), first.GetProperty("version").GetUInt32());
        Assert.False(string.IsNullOrEmpty(first.GetProperty("customerName").GetString()));
        Assert.Equal(OperationsApi.IdOf(one), OperationsApi.IdOf(Assert.Single(TeamsCalendarApi.Entries(byTeam))));
        Assert.Single(byTeam.GetProperty("teams").EnumerateArray());
        Assert.Empty(TeamsCalendarApi.Entries(installation));
        Assert.All(installation.GetProperty("teams").EnumerateArray(), t => Assert.Equal("installation", t.GetProperty("kind").GetString()));
        Assert.Equal(OperationsApi.IdOf(two), OperationsApi.IdOf(Assert.Single(TeamsCalendarApi.Entries(onTheWay))));
    }

    [Fact]
    public async Task S16_7_a_scheduled_visit_shows_for_aftersales_view_and_is_hidden_without_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 1);
        var unit = await AftersalesApi.FirstUnitIdAsync(owner, orderId);
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unit);
        var team = await OperationsApi.TeamAsync(factory, "installation");
        var sunday = TeamsCalendarApi.Sunday();
        var scheduled = await AftersalesApi.ScheduleAsync(owner, ticket, TeamsCalendarApi.Iso(sunday.AddDays(3)), "pm", team);
        Assert.True(scheduled.IsSuccessStatusCode, await scheduled.Content.ReadAsStringAsync());
        using var plain = AftersalesApi.ClientWith(factory, "delivery.view");

        var shown = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6));
        var services = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6), "&kind=service&status=planned");
        var hidden = await TeamsCalendarApi.CalendarAsync(plain, sunday, sunday.AddDays(6));

        var visit = Assert.Single(TeamsCalendarApi.Entries(shown));
        Assert.True(shown.GetProperty("visitsVisible").GetBoolean());
        Assert.Equal("visit", visit.GetProperty("type").GetString());
        Assert.Equal("service", visit.GetProperty("kind").GetString());
        Assert.Equal("scheduled", visit.GetProperty("status").GetString());
        Assert.Equal("pm", visit.GetProperty("window").GetString());
        Assert.Equal(team, visit.GetProperty("teamId").GetGuid());
        Assert.Equal(ticket.GetProperty("no").GetString(), visit.GetProperty("ticketNo").GetString());
        Assert.StartsWith(ticket.GetProperty("orderNo").GetString()!, visit.GetProperty("doorCode").GetString(), StringComparison.Ordinal);
        Assert.Single(TeamsCalendarApi.Entries(services));
        Assert.False(hidden.GetProperty("visitsVisible").GetBoolean());
        Assert.Empty(TeamsCalendarApi.Entries(hidden));
    }

    [Fact]
    public async Task S16_8_three_jobs_on_a_team_that_takes_two_are_over_booked_and_a_failed_job_does_not_count()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق صغير", "delivery", ["خالد"], capacity: 2));
        var teamId = OperationsApi.IdOf(team);
        var monday = TeamsCalendarApi.Sunday().AddDays(1);
        await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamId, monday);
        await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamId, monday, "pm");
        var third = await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamId, monday, "pm");

        var over = (await TeamsCalendarApi.CalendarAsync(owner, monday, monday)).GetProperty("load").EnumerateArray().Single(l => l.GetProperty("teamId").GetGuid() == teamId);
        Assert.Equal(HttpStatusCode.OK, (await OperationsApi.StatusAsync(owner, third, "failed")).StatusCode);
        var fine = (await TeamsCalendarApi.CalendarAsync(owner, monday, monday)).GetProperty("load").EnumerateArray().Single(l => l.GetProperty("teamId").GetGuid() == teamId);

        Assert.Equal(3, over.GetProperty("count").GetInt32());
        Assert.Equal(2, over.GetProperty("capacity").GetInt32());
        Assert.True(over.GetProperty("over").GetBoolean());
        Assert.Equal(2, fine.GetProperty("count").GetInt32());
        Assert.False(fine.GetProperty("over").GetBoolean());
    }

    [Theory]
    [InlineData("?from=2026-12-01&to=2027-01-12")]
    [InlineData("?from=2026-12-10&to=2026-12-01")]
    [InlineData("?from=2026-12-01")]
    public async Task S16_9_a_period_longer_than_42_days_reversed_or_half_given_is_refused(string query)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.GetAsync(TeamsCalendarApi.Calendar + query);
        var badKind = await owner.GetAsync(TeamsCalendarApi.Calendar + "?kind=foo");
        var fortyTwo = await owner.GetAsync(TeamsCalendarApi.Calendar + "?from=2026-12-01&to=2027-01-11");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Calendar.RangeInvalid", await OperationsApi.CodeOf(response));
        Assert.Equal(HttpStatusCode.BadRequest, badKind.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fortyTwo.StatusCode);
    }

    [Fact]
    public async Task S16_10_a_move_goes_through_the_job_edit_counts_a_new_day_and_keeps_the_job_rules()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var sunday = TeamsCalendarApi.Sunday();
        var teamA = await OperationsApi.TeamAsync(factory, "delivery");
        var teamB = await OperationsApi.TeamAsync(factory, "delivery", 1);
        var installers = await OperationsApi.TeamAsync(factory, "installation");
        var job = await TeamsCalendarApi.DeliveryJobAsync(owner, products, teamA, sunday.AddDays(1));
        await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6)); // cached now

        object Move(Guid team, DateOnly day) => new { teamId = team, date = TeamsCalendarApi.Iso(day), window = "am", address = job.GetProperty("address").GetString() };
        var url = $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}";
        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(job), Move(teamA, sunday.AddDays(3)));
        var afterMove = await moved.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(job), Move(teamB, sunday.AddDays(3)));
        var otherTeam = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterMove), Move(teamB, sunday.AddDays(3)));
        var afterTeam = await otherTeam.Content.ReadFromJsonAsync<JsonElement>();
        var friday = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterTeam), Move(teamB, sunday.AddDays(5)));
        var wrongKind = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(afterTeam), Move(installers, sunday.AddDays(3)));
        var calendar = await TeamsCalendarApi.CalendarAsync(owner, sunday, sunday.AddDays(6));

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(1, afterMove.GetProperty("rescheduleCount").GetInt32());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherTeam.StatusCode);
        Assert.Equal(1, afterTeam.GetProperty("rescheduleCount").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, friday.StatusCode);
        Assert.Equal("Job.Weekend", await OperationsApi.CodeOf(friday));
        Assert.Equal(HttpStatusCode.BadRequest, wrongKind.StatusCode);
        Assert.Equal("Job.KindMismatch", await OperationsApi.CodeOf(wrongKind));
        var entry = Assert.Single(TeamsCalendarApi.Entries(calendar));
        Assert.Equal(TeamsCalendarApi.Iso(sunday.AddDays(3)), entry.GetProperty("date").GetString());
        Assert.Equal(teamB, entry.GetProperty("teamId").GetGuid());
        Assert.Equal(afterTeam.GetProperty("version").GetUInt32(), entry.GetProperty("version").GetUInt32());
    }

    [Fact]
    public async Task S16_11_a_holiday_is_added_once_a_day_named_deleted_and_needs_delivery_edit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = AftersalesApi.ClientWith(factory, "delivery.view");
        var day = TeamsCalendarApi.Iso(TeamsCalendarApi.Sunday().AddDays(1));
        await factory.ExecuteAsync("TRUNCATE outbox.messages;");

        var created = await owner.PostAsJsonAsync(TeamsCalendarApi.Holidays, new { date = day, name = "العيد", nameEn = "Eid" });
        var holiday = await created.Content.ReadFromJsonAsync<JsonElement>();
        var twice = await owner.PostAsJsonAsync(TeamsCalendarApi.Holidays, new { date = day, name = "مرة ثانية" });
        var noName = await owner.PostAsJsonAsync(TeamsCalendarApi.Holidays, new { date = TeamsCalendarApi.Iso(TeamsCalendarApi.Sunday().AddDays(2)), name = " " });
        var forbidden = await viewer.PostAsJsonAsync(TeamsCalendarApi.Holidays, new { date = day, name = "x" });
        var listed = await OperationsApi.GetAsync(viewer, $"{TeamsCalendarApi.Holidays}?from={day}&to={day}");
        var events = await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE payload::text LIKE '%\"holidays\"%'");
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{TeamsCalendarApi.Holidays}/{OperationsApi.IdOf(holiday)}", OperationsApi.Etag(holiday));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Eid", holiday.GetProperty("nameEn").GetString());
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("Holiday.Duplicate", await OperationsApi.CodeOf(twice));
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Equal("Holiday.NameInvalid", await OperationsApi.CodeOf(noName));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Single(listed.EnumerateArray());
        Assert.True(events >= 1);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.holidays"));
    }

    [Fact]
    public async Task S16_12_the_job_card_is_an_inline_pdf_named_after_the_order_and_the_language_and_the_job_are_checked()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var job = await TeamsCalendarApi.DeliveryJobAsync(owner, products, await OperationsApi.TeamAsync(factory, "delivery"), TeamsCalendarApi.Sunday().AddDays(1));
        var url = $"{OperationsApi.Jobs}/{OperationsApi.IdOf(job)}/card.pdf";

        var arabic = await owner.GetAsync(url);
        var english = await owner.GetAsync(url + "?lang=en");
        var badLang = await owner.GetAsync(url + "?lang=xx");
        var missing = await owner.GetAsync($"{OperationsApi.Jobs}/{Guid.NewGuid()}/card.pdf");

        Assert.Equal(HttpStatusCode.OK, arabic.StatusCode);
        Assert.Equal("application/pdf", arabic.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"job-{job.GetProperty("orderNo").GetString()}-delivery.pdf", arabic.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Equal("inline", arabic.Content.Headers.ContentDisposition.DispositionType);
        var bytes = await arabic.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4), StringComparison.Ordinal);
        Assert.Equal(1, Pages(bytes));
        Assert.Equal(HttpStatusCode.OK, english.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badLang.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task S16_13_the_card_of_an_installed_order_prints_the_door_unit_codes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (orderId, no, _) = await AftersalesApi.InstalledByJobAsync(factory, owner, products, 2);
        var jobId = Guid.Parse(await factory.ScalarAsync($"SELECT id FROM operations.jobs WHERE order_id = '{orderId}' AND kind = 'installation'"));

        var pdf = await (await owner.GetAsync($"{OperationsApi.Jobs}/{jobId}/card.pdf?lang=en")).Content.ReadAsByteArrayAsync();
        using var document = PdfDocument.Open(pdf);
        var text = string.Concat(document.GetPages().Select(p => p.Text)).Replace(" ", string.Empty, StringComparison.Ordinal);

        Assert.Contains($"{no}-1-1", text, StringComparison.Ordinal);
        Assert.Contains($"{no}-1-2", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S16_14_the_day_sheet_is_a_summary_page_and_a_card_per_job_and_an_empty_day_is_one_page()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var team = await OperationsApi.TeamAsync(factory, "delivery");
        var monday = TeamsCalendarApi.Sunday().AddDays(1);
        await TeamsCalendarApi.DeliveryJobAsync(owner, products, team, monday);
        await TeamsCalendarApi.DeliveryJobAsync(owner, products, team, monday, "pm");

        var full = await owner.GetAsync($"{OperationsApi.Teams}/{team}/day-sheet.pdf?date={TeamsCalendarApi.Iso(monday)}");
        var empty = await owner.GetAsync($"{OperationsApi.Teams}/{team}/day-sheet.pdf?date={TeamsCalendarApi.Iso(monday.AddDays(1))}&lang=en");
        var missing = await owner.GetAsync($"{OperationsApi.Teams}/{Guid.NewGuid()}/day-sheet.pdf");

        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        Assert.Equal($"day-sheet-{TeamsCalendarApi.Iso(monday)}.pdf", full.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Equal(3, Pages(await full.Content.ReadAsByteArrayAsync()));
        Assert.Equal(1, Pages(await empty.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task S16_15_the_technician_role_has_its_four_permissions_and_the_contract_gives_the_active_teams_of_a_user()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, Noura);
        var active = await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق ن", "delivery", [new { name = "نورة", userId = noura }]));
        await TeamsCalendarApi.CreateTeamOkAsync(owner, TeamsCalendarApi.TeamBody("فريق موقوف", "installation", [new { name = "نورة", userId = noura }], active: false));

        using var scope = factory.Services.CreateScope();
        var teams = await scope.ServiceProvider.GetRequiredService<ITechnicianTeams>().TeamIdsAsync(noura, CancellationToken.None);
        var none = await scope.ServiceProvider.GetRequiredService<ITechnicianTeams>().TeamIdsAsync(Guid.NewGuid(), CancellationToken.None);
        var permissions = (await factory.ScalarAsync(
            "SELECT string_agg(p.perm, ',' ORDER BY p.perm) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'technician'")).Split(',');

        Assert.Equal([OperationsApi.IdOf(active)], teams);
        Assert.Empty(none);
        Assert.Equal(["aftersales.edit", "aftersales.view", "delivery.edit", "delivery.view"], permissions);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.roles WHERE code = 'technician' AND is_system"));
    }

    [Theory]
    [InlineData("/api/v1/calendar")]
    [InlineData("/api/v1/holidays")]
    public async Task S16_16_without_delivery_view_403_and_without_signing_in_401(string url)
    {
        using var nobody = AftersalesApi.ClientWith(factory, "orders.view");
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync($"/api/v1/jobs/{Guid.NewGuid()}/card.pdf")).StatusCode);
    }

    [Fact]
    public async Task S16_17_the_seeded_teams_take_four_a_day_and_the_columns_have_their_defaults()
    {
        Assert.Equal("4", await factory.ScalarAsync(
            "SELECT column_default FROM information_schema.columns WHERE table_schema = 'operations' AND table_name = 'teams' AND column_name = 'daily_capacity'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.teams WHERE daily_capacity <> 4"));
        Assert.Equal("YES", await factory.ScalarAsync(
            "SELECT is_nullable FROM information_schema.columns WHERE table_schema = 'operations' AND table_name = 'team_members' AND column_name = 'user_id'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.team_members WHERE user_id IS NOT NULL"));
    }
}

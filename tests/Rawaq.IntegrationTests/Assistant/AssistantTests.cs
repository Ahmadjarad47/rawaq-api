using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Features.Assistant.Questions.Common;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;
using static Rawaq.IntegrationTests.Assistant.AssistantApi;

namespace Rawaq.IntegrationTests.Assistant;

/// <summary>The acceptance scenarios of part 11 (spec section 9), all with the fake model: no API key, no network.</summary>
[Collection(ApiCollection.Name)]
public sealed class AssistantTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly FakeAssistantModel _model = new();
    private readonly List<WebApplicationFactory<Program>> _hosts = [];

    public async Task InitializeAsync() => await factory.ExecuteAsync("TRUNCATE assistant.conversations CASCADE;");

    public async Task DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.DisposeAsync();
        }
    }

    private WebApplicationFactory<Program> Host(params (string Key, string Value)[] settings)
    {
        var host = HostWith(factory, _model, settings);
        _hosts.Add(host);
        return host;
    }

    private static string Name(SseEvent e) => e.Name;

    [Fact]
    public async Task S11_1_without_a_key_the_assistant_is_off_but_chats_still_read()
    {
        var (_, client) = User(factory, null, "dashboard.view");

        var status = await client.GetFromJsonAsync<JsonElement>($"{Base}/status");
        Assert.False(status.GetProperty("enabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("model").ValueKind);

        var conversation = await NewConversationAsync(client);
        var asked = await PostQuestionAsync(client, IdOf(conversation), "كم مبيعات هالشهر؟");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, asked.StatusCode);
        Assert.Equal("Assistant.Disabled", await CodeOf(asked));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM assistant.messages"));

        var list = await client.GetAsync($"{Base}/conversations");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    [Fact]
    public async Task S11_2_without_the_permissions_every_route_is_403()
    {
        var host = Host();
        var id = Guid.CreateVersion7();
        factory.Permissions.Grant(id, "dashboard.view");
        var client = factory.ClientFor(id, host);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Base}/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{Base}/conversations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Base}/conversations", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostQuestionAsync(client, Guid.CreateVersion7(), "سؤال")).StatusCode);

        var (_, chatter) = User(factory, host);
        Assert.Equal(HttpStatusCode.Forbidden, (await chatter.GetAsync($"{Base}/usage")).StatusCode);
    }

    [Fact]
    public async Task S11_3_the_model_is_offered_only_the_tools_the_user_holds_in_a_fixed_order()
    {
        var host = Host();
        var (_, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);

        await AskAsync(client, IdOf(conversation), "شو الوضع اليوم؟");

        var request = Assert.Single(_model.RequestList);
        Assert.Equal(["get_dashboard_snapshot", "get_sales", "get_site_traffic"], request.Tools.Select(t => t.Name));
        Assert.Equal(AssistantPrompt.System, request.System);
        Assert.All(request.Tools, t => Assert.False(t.InputSchema.GetProperty("additionalProperties").GetBoolean()));
    }

    [Fact]
    public async Task S11_4_a_tool_the_user_may_not_use_is_refused_and_never_runs()
    {
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_profit", new { from = "2026-11-01", to = "2026-11-30", customer_limit = (int?)null }));
        _model.Reply("ما فيني إعطيك الأرباح.");

        var events = await AskAsync(client, IdOf(conversation), "كم الربح الشهر الماضي؟");

        var tool = events.Last(e => e.Name == "tool");
        Assert.Equal("denied", tool.Data.GetProperty("status").GetString());
        var result = Assert.Single(ToolResults(_model.RequestList[1]));
        Assert.True(result.IsError);
        Assert.Contains("صلاحية", result.Content, StringComparison.Ordinal);
        Assert.Contains("accounting.view", result.Content, StringComparison.Ordinal);
        Assert.Contains("get_profit(denied)", await factory.ScalarAsync($"SELECT details FROM public.audit_log WHERE action = 'assistant.ask' AND actor_id = '{userId}'"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task S11_5_the_stream_runs_start_tools_text_done_and_both_messages_are_stored()
    {
        await factory.ResetOrdersAsync();
        var host = Host();
        var (_, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_dashboard_snapshot", new { }));
        _model.Reply("المبيعات ممتازة.");

        var events = await AskAsync(client, IdOf(conversation), "كيف الشغل؟");

        Assert.Equal("start", events[0].Name);
        Assert.Equal("done", events[^1].Name);
        var tools = events.Where(e => e.Name == "tool").Select(e => e.Data.GetProperty("status").GetString()).ToList();
        Assert.Equal(["running", "done"], tools);
        Assert.Equal("عم إقرأ ملخص اليوم…", events.First(e => e.Name == "tool").Data.GetProperty("label").GetString());
        var text = string.Concat(events.Where(e => e.Name == "delta").Select(e => e.Data.GetProperty("text").GetString()));
        Assert.Contains("المبيعات ممتازة.", text, StringComparison.Ordinal);

        var done = events[^1].Data;
        Assert.Equal("complete", done.GetProperty("status").GetString());
        Assert.Equal(200, done.GetProperty("usage").GetProperty("inputTokens").GetInt32());

        var chat = await client.GetFromJsonAsync<JsonElement>($"{Base}/conversations/{IdOf(conversation)}");
        var messages = chat.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["user", "assistant"], messages.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal("كيف الشغل؟", messages[0].GetProperty("text").GetString());
        Assert.Equal("get_dashboard_snapshot", messages[1].GetProperty("tools")[0].GetProperty("name").GetString());
        Assert.Equal("كيف الشغل؟", chat.GetProperty("title").GetString());
        Assert.Equal(1, chat.GetProperty("questionCount").GetInt32());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM assistant.conversations WHERE in_flight_since IS NOT NULL"));

        // The snapshot the model got is the dashboard's numbers, without the profit (no accounting.view).
        var snapshot = JsonDocument.Parse(Assert.Single(ToolResults(_model.RequestList[1])).Content).RootElement;
        Assert.True(snapshot.TryGetProperty("statusCounts", out _));
        Assert.False(snapshot.TryGetProperty("profitAllTime", out _));
    }

    [Fact]
    public async Task S11_6_tool_numbers_are_the_reports_numbers()
    {
        await factory.ResetOrdersAsync();
        var host = Host();
        var (_, client) = User(factory, host, "dashboard.view", "accounting.view");
        var conversation = await NewConversationAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        var from = firstOfMonth.AddMonths(-5);
        _model.CallTools(
            ("get_sales", new { from = from.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), to = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), group_by = "month", limit = (int?)null }),
            ("get_profit", new { from = firstOfMonth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), to = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), customer_limit = (int?)null }));
        _model.Reply("هي الأرقام.");

        await AskAsync(client, IdOf(conversation), "قارن المبيعات");

        var results = ToolResults(_model.RequestList[1]);
        var sales = JsonDocument.Parse(results[0].Content).RootElement;
        var profit = JsonDocument.Parse(results[1].Content).RootElement;
        var monthly = await client.GetFromJsonAsync<JsonElement>($"/api/v1/insights/revenue/monthly?months=6&end={today:yyyy-MM}");
        var rows = sales.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(6, rows.Count);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(monthly[i].GetProperty("sales").GetDecimal(), rows[i].GetProperty("sales").GetDecimal());
            Assert.Equal(monthly[i].GetProperty("collected").GetDecimal(), rows[i].GetProperty("collected").GetDecimal());
        }

        var report = await client.GetFromJsonAsync<JsonElement>("/api/v1/insights/profit?period=month");
        Assert.Equal(report.GetProperty("stats").GetProperty("profit").GetDecimal(), profit.GetProperty("stats").GetProperty("profit").GetDecimal());
        Assert.Equal(report.GetProperty("stats").GetProperty("revenue").GetDecimal(), profit.GetProperty("stats").GetProperty("revenue").GetDecimal());
    }

    [Fact]
    public async Task S11_7_someone_elses_conversation_does_not_exist()
    {
        var host = Host();
        var (_, owner) = User(factory, host);
        var (_, other) = User(factory, host);
        var conversation = await NewConversationAsync(owner);
        var id = IdOf(conversation);
        var etag = $"\"{conversation.GetProperty("version").GetUInt32()}\"";

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Base}/conversations/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostQuestionAsync(other, id, "سؤال")).StatusCode);
        var rename = new HttpRequestMessage(HttpMethod.Patch, $"{Base}/conversations/{id}") { Content = JsonContent.Create(new { title = "x" }) };
        rename.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.NotFound, (await other.SendAsync(rename)).StatusCode);
        var delete = new HttpRequestMessage(HttpMethod.Delete, $"{Base}/conversations/{id}");
        delete.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.NotFound, (await other.SendAsync(delete)).StatusCode);
        var list = await other.GetFromJsonAsync<JsonElement>($"{Base}/conversations");
        Assert.Empty(list.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task S11_8_a_second_question_while_one_is_answered_is_409()
    {
        var host = Host();
        var (_, client) = User(factory, host);
        var conversation = await NewConversationAsync(client);
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        _model.Enqueue((_, ct) => SlowAsync(started, release, ct));

        var first = PostQuestionAsync(client, IdOf(conversation), "الأول");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var second = await PostQuestionAsync(client, IdOf(conversation), "التاني");
        release.SetResult();
        var firstResponse = await first;

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("Assistant.Busy", await CodeOf(second));
        Assert.Equal("done", Parse(await firstResponse.Content.ReadAsStringAsync())[^1].Name);
    }

    [Fact]
    public async Task S11_9_the_seventh_question_in_a_minute_is_429_and_the_daily_quota_too()
    {
        var limited = Host(("RateLimiting:Assistant:Tokens", "6"), ("RateLimiting:Assistant:PerMinute", "6"));
        var (_, client) = User(factory, limited);
        var conversation = await NewConversationAsync(client);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await PostQuestionAsync(client, IdOf(conversation), "سؤال " + i)).StatusCode);
        }

        var seventh = await PostQuestionAsync(client, IdOf(conversation), "السابع");
        Assert.Equal(HttpStatusCode.TooManyRequests, seventh.StatusCode);
        Assert.Equal("RateLimit.Exceeded", await CodeOf(seventh));
        Assert.True(seventh.Headers.Contains("Retry-After"));

        var daily = Host(("Assistant:DailyQuestionsPerUser", "1"));
        var (_, quota) = User(factory, daily);
        var chat = await NewConversationAsync(quota);
        await AskAsync(quota, IdOf(chat), "أول سؤال");
        var over = await PostQuestionAsync(quota, IdOf(chat), "تاني سؤال");
        Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode);
        Assert.Equal("Assistant.DailyLimit", await CodeOf(over));
        var status = await quota.GetFromJsonAsync<JsonElement>($"{Base}/status");
        Assert.Equal(1, status.GetProperty("limits").GetProperty("usedToday").GetInt32());
    }

    [Fact]
    public async Task S11_10_a_full_conversation_takes_no_more_questions()
    {
        var host = Host(("Assistant:MaxQuestionsPerConversation", "2"));
        var (_, client) = User(factory, host);
        var conversation = await NewConversationAsync(client);
        await AskAsync(client, IdOf(conversation), "1");
        await AskAsync(client, IdOf(conversation), "2");

        var third = await PostQuestionAsync(client, IdOf(conversation), "3");

        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("Assistant.ConversationFull", await CodeOf(third));
    }

    [Fact]
    public async Task S11_11_the_next_question_replays_the_first_answer_exactly()
    {
        await factory.ResetOrdersAsync();
        var host = Host();
        var (_, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_dashboard_snapshot", new { }));
        _model.Reply("أول جواب.");
        await AskAsync(client, IdOf(conversation), "أول سؤال");
        _model.Reply("تاني جواب.");

        await AskAsync(client, IdOf(conversation), "تاني سؤال");

        var requests = _model.RequestList;
        var first = requests[1];
        var answerTurn = requests[2].Messages;

        // question 1, tool call, tool results, final answer, question 2
        Assert.Equal(5, answerTurn.Count);
        Assert.Equal(Json(first.Messages), Json([.. answerTurn.Take(3)]));
        var finalTurn = answerTurn[3];
        Assert.Equal("sig-2", finalTurn.Content.OfType<ThinkingBlock>().Single().Signature);
        Assert.Contains("تاني سؤال", answerTurn[4].Content.OfType<TextBlock>().Single().Text, StringComparison.Ordinal);
        Assert.StartsWith("[context] today: ", answerTurn[4].Content.OfType<TextBlock>().Single().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S11_12_a_bad_tool_input_comes_back_as_an_error_the_model_can_fix()
    {
        var host = Host();
        var (_, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(
            ("get_sales", new { from = "2026-12-01", to = "2026-11-01", group_by = "month", limit = (int?)null }),
            ("get_sales", new { from = "2024-01-01", to = "2026-12-01", group_by = "month", limit = (int?)null }));
        _model.Reply("تصحّح.");

        var events = await AskAsync(client, IdOf(conversation), "المبيعات");

        var results = ToolResults(_model.RequestList[1]);
        Assert.All(results, r => Assert.True(r.IsError));
        Assert.Contains("from", results[0].Content, StringComparison.Ordinal);
        Assert.Contains("731", results[1].Content, StringComparison.Ordinal);
        Assert.Equal("done", events[^1].Name);
        Assert.Equal(["error", "error"], events.Where(e => e.Name == "tool" && e.Data.GetProperty("status").GetString() != "running").Select(e => e.Data.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task S11_13_an_upstream_failure_ends_the_stream_with_an_error_and_frees_the_chat()
    {
        var host = Host();
        var (_, client) = User(factory, host);
        var conversation = await NewConversationAsync(client);
        _model.FailAfterText();

        var events = await AskAsync(client, IdOf(conversation), "سؤال");

        Assert.Equal("error", events[^1].Name);
        Assert.Equal("Assistant.Upstream", events[^1].Data.GetProperty("code").GetString());
        Assert.Equal("failed", await factory.ScalarAsync("SELECT status FROM assistant.messages WHERE role = 'assistant'"));
        Assert.Equal("Assistant.Upstream", await factory.ScalarAsync("SELECT error_code FROM assistant.messages WHERE role = 'assistant'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM assistant.conversations WHERE in_flight_since IS NOT NULL"));

        // The failed answer is left out of the next replay; its question stays.
        _model.Reply("هلق تمام.");
        Assert.Equal("done", (await AskAsync(client, IdOf(conversation), "مرة تانية"))[^1].Name);
        var replay = _model.RequestList[^1].Messages;
        Assert.Equal(2, replay.Count);
        Assert.All(replay, m => Assert.Equal("user", m.Role));
    }

    [Fact]
    public async Task S11_14_when_the_client_leaves_the_partial_answer_is_stored_as_interrupted()
    {
        var host = Host();
        var (_, client) = User(factory, host);
        var conversation = await NewConversationAsync(client);
        _model.Enqueue((_, ct) => EndlessAsync(ct));

        using var cancel = new CancellationTokenSource();
        var request = new HttpRequestMessage(HttpMethod.Post, $"{Base}/conversations/{IdOf(conversation)}/messages") { Content = JsonContent.Create(new { text = "طويل" }) };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        await using (var body = await response.Content.ReadAsStreamAsync(cancel.Token))
        {
            var buffer = new byte[256];
            var read = 0;
            while (!System.Text.Encoding.UTF8.GetString(buffer, 0, read).Contains("event: delta", StringComparison.Ordinal))
            {
                read += await body.ReadAsync(buffer.AsMemory(read), cancel.Token);
            }

            await cancel.CancelAsync();
        }

        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (await factory.CountAsync("SELECT count(*) FROM assistant.messages WHERE role = 'assistant'") == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }

        Assert.Equal("interrupted", await factory.ScalarAsync("SELECT status FROM assistant.messages WHERE role = 'assistant'"));
        Assert.Equal("جزء", await factory.ScalarAsync("SELECT text FROM assistant.messages WHERE role = 'assistant'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM assistant.conversations WHERE in_flight_since IS NOT NULL"));
    }

    [Fact]
    public async Task S11_15_after_the_last_tool_round_the_model_must_answer_without_tools()
    {
        var host = Host(("Assistant:MaxToolRounds", "2"));
        var (_, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_site_traffic", new { from = "2026-11-01", to = "2026-11-30" }));
        _model.CallTools(("get_site_traffic", new { from = "2026-10-01", to = "2026-10-31" }));
        _model.Reply("الخلاصة.");

        var events = await AskAsync(client, IdOf(conversation), "الزيارات");

        Assert.Equal("done", events[^1].Name);
        Assert.Equal([true, true, false], _model.RequestList.Select(r => r.AllowTools));
    }

    [Fact]
    public async Task S11_16_every_question_is_audited_without_its_text()
    {
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_site_traffic", new { from = "2026-11-01", to = "2026-11-30" }));
        _model.Reply("تمام.");

        await AskAsync(client, IdOf(conversation), "سؤال سري جداً عن الزيارات");

        var details = await factory.ScalarAsync($"SELECT details FROM public.audit_log WHERE action = 'assistant.ask' AND actor_id = '{userId}'");
        Assert.Contains("get_site_traffic", details, StringComparison.Ordinal);
        Assert.Contains("in=200", details, StringComparison.Ordinal);
        Assert.DoesNotContain("سري", details, StringComparison.Ordinal);
        Assert.Equal(userId.ToString(), await factory.ScalarAsync($"SELECT actor_id::text FROM public.audit_log WHERE action = 'assistant.ask' AND actor_id = '{userId}'"));
        Assert.Equal("data", await factory.ScalarAsync($"SELECT category FROM public.audit_log WHERE action = 'assistant.ask' AND actor_id = '{userId}'"));
    }

    [Fact]
    public async Task S11_17_tool_results_carry_no_phone_email_or_notes()
    {
        await factory.ResetOrdersAsync();
        var host = Host();
        var (_, client) = User(factory, host, "customers.view", "orders.view");
        var conversation = await NewConversationAsync(client);
        var orderNo = await factory.ScalarAsync("SELECT order_no FROM sales.orders ORDER BY order_no LIMIT 1");
        _model.CallTools(
            ("find_customers", new { query = (string?)null, sort = "total", limit = 50 }),
            ("get_order", new { order_no = orderNo }));
        _model.Reply("تمام.");

        await AskAsync(client, IdOf(conversation), "العملاء");

        var results = ToolResults(_model.RequestList[1]);
        Assert.All(results, r => Assert.False(r.IsError, r.Content));
        var phone = await factory.ScalarAsync($"SELECT phone FROM crm.customers WHERE id = '{CrmSeedCatalog.CustomerId(1)}'");
        foreach (var result in results)
        {
            Assert.DoesNotContain(phone, result.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("\"phone\"", result.Content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"email\"", result.Content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"notes\"", result.Content, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"address\"", result.Content, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(orderNo, results[1].Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S11_18_rename_needs_if_match_and_delete_takes_the_messages()
    {
        var host = Host();
        var (_, client) = User(factory, host);
        var conversation = await NewConversationAsync(client, "قديم");
        var id = IdOf(conversation);
        await AskAsync(client, id, "سؤال");
        var current = await client.GetAsync($"{Base}/conversations/{id}");
        var etag = current.Headers.ETag!.Tag;

        var missing = await client.PatchAsJsonAsync($"{Base}/conversations/{id}", new { title = "جديد" });
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);

        var stale = new HttpRequestMessage(HttpMethod.Patch, $"{Base}/conversations/{id}") { Content = JsonContent.Create(new { title = "جديد" }) };
        stale.Headers.TryAddWithoutValidation("If-Match", "\"1\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await client.SendAsync(stale)).StatusCode);

        var rename = new HttpRequestMessage(HttpMethod.Patch, $"{Base}/conversations/{id}") { Content = JsonContent.Create(new { title = "جديد" }) };
        rename.Headers.TryAddWithoutValidation("If-Match", etag);
        var renamed = await client.SendAsync(rename);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("جديد", (await renamed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        var delete = new HttpRequestMessage(HttpMethod.Delete, $"{Base}/conversations/{id}");
        delete.Headers.TryAddWithoutValidation("If-Match", renamed.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(delete)).StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM assistant.messages WHERE conversation_id = '{id}'"));
    }

    /// <summary>Takes a permission away from the probe user's role and evicts their cached rights, as a real role or exception change does.</summary>
    private async Task RemovePermissionAsync(WebApplicationFactory<Program> host, Guid userId, string permission)
    {
        await factory.ExecuteAsync($"DELETE FROM identity.role_permissions WHERE perm = '{permission}' AND role_id = (SELECT role_id FROM identity.users WHERE id = '{userId}')");
        await host.Services.GetRequiredService<ICacheService>().RemoveByTagAsync($"users:{userId}");
    }

    [Fact]
    public async Task R7_deleting_a_chat_does_not_give_its_questions_back_to_the_daily_quota()
    {
        var host = Host(("Assistant:DailyQuestionsPerUser", "1"));
        var (_, client) = User(factory, host);
        var first = await NewConversationAsync(client);
        await AskAsync(client, IdOf(first), "أول سؤال");
        var etag = (await client.GetAsync($"{Base}/conversations/{IdOf(first)}")).Headers.ETag!.Tag;
        var delete = new HttpRequestMessage(HttpMethod.Delete, $"{Base}/conversations/{IdOf(first)}");
        delete.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(delete)).StatusCode);

        var second = await NewConversationAsync(client);
        var over = await PostQuestionAsync(client, IdOf(second), "تاني سؤال");

        Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode);
        Assert.Equal("Assistant.DailyLimit", await CodeOf(over));
        Assert.Equal(1, (await client.GetFromJsonAsync<JsonElement>($"{Base}/status")).GetProperty("limits").GetProperty("usedToday").GetInt32());
    }

    [Fact]
    public async Task R4_a_chat_deleted_while_its_answer_runs_still_gets_the_audit_row_and_a_lock_is_not_stale_after_five_minutes()
    {
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        var id = IdOf(conversation);
        _model.CallTools(("get_dashboard_snapshot", new { }));
        _model.ReplyAfter(() => factory.ExecuteAsync($"DELETE FROM assistant.conversations WHERE id = '{id}'"), "تمام.");

        await AskAsync(client, id, "شو الوضع؟");

        Assert.Contains("get_dashboard_snapshot", await factory.ScalarAsync($"SELECT details FROM public.audit_log WHERE action = 'assistant.ask' AND actor_id = '{userId}'"), StringComparison.Ordinal);

        // The default ceiling of one answer is 10 minutes, so a 6-minute-old lock still belongs to a running answer.
        var busy = await NewConversationAsync(client);
        await factory.ExecuteAsync($"UPDATE assistant.conversations SET in_flight_since = now() - interval '6 minutes' WHERE id = '{IdOf(busy)}'");
        var etag = (await client.GetAsync($"{Base}/conversations/{IdOf(busy)}")).Headers.ETag!.Tag;
        var delete = new HttpRequestMessage(HttpMethod.Delete, $"{Base}/conversations/{IdOf(busy)}");
        delete.Headers.TryAddWithoutValidation("If-Match", etag);
        var refused = await client.SendAsync(delete);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Assistant.Busy", await CodeOf(refused));
    }

    [Fact]
    public async Task A_permission_removed_while_an_answer_runs_applies_to_the_tool_calls_that_follow()
    {
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallToolsAfter(() => RemovePermissionAsync(host, userId, "dashboard.view"), ("get_dashboard_snapshot", new { }));
        _model.Reply("ما فيني.");

        var events = await AskAsync(client, IdOf(conversation), "شو الوضع؟");

        Assert.Equal("denied", events.Last(e => e.Name == "tool").Data.GetProperty("status").GetString());
        var result = Assert.Single(ToolResults(_model.RequestList[1]));
        Assert.True(result.IsError);
        Assert.Contains("dashboard.view", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_user_suspended_while_an_answer_runs_gets_no_more_tool_calls()
    {
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallToolsAfter(
            async () =>
            {
                await factory.ExecuteAsync($"UPDATE identity.users SET status = 'suspended' WHERE id = '{userId}'");
                await host.Services.GetRequiredService<ICacheService>().RemoveByTagAsync($"users:{userId}");
            },
            ("get_dashboard_snapshot", new { }));

        var events = await AskAsync(client, IdOf(conversation), "شو الوضع؟");

        Assert.Equal("error", events[^1].Name);
        Assert.DoesNotContain(events, e => e.Name == "tool" && e.Data.GetProperty("status").GetString() == "done");
        Assert.Single(_model.RequestList);
    }

    [Fact]
    public async Task A_stored_tool_result_is_not_replayed_once_the_user_lost_its_permission()
    {
        await factory.ResetOrdersAsync();
        var host = Host();
        var (userId, client) = User(factory, host, "dashboard.view");
        var conversation = await NewConversationAsync(client);
        _model.CallTools(("get_dashboard_snapshot", new { }));
        _model.Reply("أول جواب.");
        await AskAsync(client, IdOf(conversation), "أول سؤال");
        var stored = Assert.Single(ToolResults(_model.RequestList[1]));
        Assert.NotEqual(ToolCatalog.WithdrawnResult, stored.Content);

        await RemovePermissionAsync(host, userId, "dashboard.view");
        _model.Reply("تاني جواب.");
        await AskAsync(client, IdOf(conversation), "تاني سؤال");

        var replayed = Assert.Single(_model.RequestList[2].Messages.SelectMany(m => m.Content.OfType<ToolResultBlock>()));
        Assert.Equal(stored.ToolUseId, replayed.ToolUseId);
        Assert.Equal(ToolCatalog.WithdrawnResult, replayed.Content);
        Assert.True(replayed.IsError);
    }

    [Fact]
    public async Task S11_19_the_period_reports_check_their_range_and_leave_cancelled_orders_out()
    {
        await factory.ResetOrdersAsync();
        var owner = await factory.SignedInClientAsync("owner@rawaq.example");

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/insights/sales?from=2026-12-01&to=2026-11-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/insights/sales?from=2024-01-01&to=2026-11-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/insights/sales?from=2026-01-01&to=2026-12-01&groupBy=day")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/insights/sales?from=2026-01-01&to=2026-12-01&groupBy=year")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/insights/profit?from=2026-12-01")).StatusCode);

        var sales = await owner.GetFromJsonAsync<JsonElement>("/api/v1/insights/sales?from=2020-01-01&to=2021-12-31&groupBy=customer");
        Assert.Equal(0m, sales.GetProperty("totals").GetProperty("sales").GetDecimal());

        var from = await factory.ScalarAsync("SELECT min(order_date)::text FROM sales.orders");
        var to = await factory.ScalarAsync("SELECT max(order_date)::text FROM sales.orders");
        var expected = decimal.Parse(await factory.ScalarAsync("SELECT COALESCE(sum(total), 0)::text FROM sales.orders WHERE status <> 'cancelled'"), System.Globalization.CultureInfo.InvariantCulture);
        var all = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/insights/sales?from={from}&to={to}&groupBy=week");
        Assert.Equal(expected, all.GetProperty("totals").GetProperty("sales").GetDecimal());
        Assert.Equal(expected, all.GetProperty("rows").EnumerateArray().Sum(r => r.GetProperty("sales").GetDecimal()));
        Assert.All(all.GetProperty("rows").EnumerateArray(), r => Assert.Equal(DayOfWeek.Sunday, DateOnly.Parse(r.GetProperty("key").GetString()!, System.Globalization.CultureInfo.InvariantCulture).DayOfWeek));

        var profit = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/insights/profit?from={from}&to={to}");
        var allTime = await owner.GetFromJsonAsync<JsonElement>("/api/v1/insights/profit?period=all");
        Assert.Equal("custom", profit.GetProperty("period").GetString());
        Assert.Equal(allTime.GetProperty("stats").GetProperty("revenue").GetDecimal(), profit.GetProperty("stats").GetProperty("revenue").GetDecimal());
    }

    private static string Json(IReadOnlyList<ModelMessage> messages) => ModelTurnsJson.Serialize(messages);

    private static async IAsyncEnumerable<ModelEvent> SlowAsync(TaskCompletionSource started, TaskCompletionSource release, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        started.SetResult();
        await release.Task.WaitAsync(cancellationToken);
        yield return new ModelTextDelta("خلصت.");
        yield return new ModelTurnCompleted(new ModelMessage(ModelMessage.Assistant, [new TextBlock("خلصت.")]), "end_turn", ModelUsage.Zero, "fake-model");
    }

    private static async IAsyncEnumerable<ModelEvent> EndlessAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return new ModelTextDelta("جزء");
        await Task.Delay(Timeout.Infinite, cancellationToken);
        yield return new ModelTextDelta("لن يصل");
    }
}

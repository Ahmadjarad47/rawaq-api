using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.TeamPerformance;

namespace Rawaq.IntegrationTests.TeamsCalendar;

/// <summary>Spec 16 S16.18: the on-time share of part 24 on the team lanes of the calendar, for the shown period, the same as the team performance report.</summary>
[Collection(ApiCollection.Name)]
public sealed class CalendarOnTimeTests(ApiFactory factory) : IAsyncLifetime
{
    private const string From = "2026-01-01";
    private const string To = "2026-01-31";

    public Task InitializeAsync() => TeamPerformanceApi.ResetAsync(factory);

    public async Task DisposeAsync()
    {
        await TeamPerformanceApi.ResetAsync(factory);
        await factory.ReseedOperationsAsync();
    }

    private static JsonElement LaneOf(JsonElement calendar, Guid teamId) => calendar.GetProperty("teams").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == teamId);

    [Fact]
    public async Task S16_18_a_lane_shows_the_on_time_share_of_the_shown_period_as_the_team_report_does()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var team = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق الالتزام");
        var idle = await TeamPerformanceApi.NewTeamAsync(owner, "delivery", "فريق بلا إنجاز");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 0, "2026-01-05", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 1, "2026-01-06", "done", "2026-01-05 10:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 2, "2026-01-07", "done", "2026-01-07 18:00:00+03");
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 3, "2026-01-05", "done", "2026-01-08 09:00:00+03");
        // Done outside the shown period: not counted.
        await TeamPerformanceApi.InsertJobAsync(factory, team, "delivery", 4, "2026-02-03", "done", "2026-02-10 09:00:00+03");
        await TeamPerformanceApi.EvictAsync(factory);

        // A user with delivery.view only (the permission of the part 24 report) sees it.
        using var viewer = Aftersales.AftersalesApi.ClientWith(factory, "delivery.view");
        var calendar = await OperationsApi.GetAsync(viewer, $"{TeamsCalendarApi.Calendar}?from={From}&to={To}");
        var lane = LaneOf(calendar, team);
        var row = TeamPerformanceApi.RowOf(await TeamPerformanceApi.ReportAsync(owner, From, To), team);

        Assert.Equal(4, lane.GetProperty("jobsDone").GetInt32());
        Assert.Equal(3, lane.GetProperty("onTime").GetInt32());
        Assert.Equal(75.0m, lane.GetProperty("onTimePct").GetDecimal());
        Assert.Equal(row.GetProperty("onTimePct").GetDecimal(), lane.GetProperty("onTimePct").GetDecimal());
        var none = LaneOf(calendar, idle);
        Assert.Equal(0, none.GetProperty("jobsDone").GetInt32());
        Assert.Equal(JsonValueKind.Null, none.GetProperty("onTimePct").ValueKind);

        // Another period, another share: the week of the 8th to the 14th of February has the one late job.
        var february = await OperationsApi.GetAsync(viewer, $"{TeamsCalendarApi.Calendar}?from=2026-02-08&to=2026-02-14");
        Assert.Equal(0.0m, LaneOf(february, team).GetProperty("onTimePct").GetDecimal());
    }
}

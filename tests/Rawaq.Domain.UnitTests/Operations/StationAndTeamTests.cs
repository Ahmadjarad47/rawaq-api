using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 08 R6 and R13: the station capacity limits and the team members.</summary>
public sealed class StationAndTeamTests
{
    private static StationDraft Station(int? doors = 12, string? name = "التشطيب", StationKind? kind = StationKind.Finishing, int? sort = null) => new(name, null, kind, doors, true, sort);

    private static TeamDraft Team(IReadOnlyList<string>? members = null, string? name = "فريق التوصيل أ", TeamKind? kind = TeamKind.Delivery) =>
        new(name, "Delivery A", kind, members ?? ["خالد", "ناصر"], true);

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(1001)]
    [InlineData(null)]
    public void R6_a_capacity_outside_1_to_1000_is_refused(int? doors) => Assert.Equal(StationErrors.InvalidCapacity, Rawaq.Domain.Operations.Station.Create(Station(doors), 1).Error);

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void R6_the_limits_themselves_are_allowed(int doors) => Assert.True(Rawaq.Domain.Operations.Station.Create(Station(doors), 1).IsSuccess);

    [Fact]
    public void A_station_needs_a_name_and_a_kind_and_takes_the_next_position_unless_one_is_given()
    {
        Assert.Equal(StationErrors.NameInvalid, Rawaq.Domain.Operations.Station.Create(Station(name: " "), 1).Error);
        Assert.Equal(StationErrors.KindInvalid, Rawaq.Domain.Operations.Station.Create(Station(kind: null), 1).Error);
        Assert.Equal(StationErrors.SortOrderInvalid, Rawaq.Domain.Operations.Station.Create(Station(sort: 5000), 1).Error);
        Assert.Equal(5, Rawaq.Domain.Operations.Station.Create(Station(), 5).Value.SortOrder);
        Assert.Equal(2, Rawaq.Domain.Operations.Station.Create(Station(sort: 2), 5).Value.SortOrder);
    }

    [Fact]
    public void An_edit_keeps_the_position_when_none_is_sent()
    {
        var station = Rawaq.Domain.Operations.Station.Create(Station(), 3).Value;

        Assert.True(station.Update(Station(doors: 16)).IsSuccess);

        Assert.Equal(16, station.DoorsPerDay);
        Assert.Equal(3, station.SortOrder);
    }

    [Fact]
    public void R13_a_team_needs_at_least_one_named_member()
    {
        Assert.Equal(TeamErrors.NoMembers, Rawaq.Domain.Operations.Team.Create(Team([])).Error);
        Assert.Equal(TeamErrors.NoMembers, Rawaq.Domain.Operations.Team.Create(Team([" ", ""])).Error);
        Assert.Equal(TeamErrors.MemberInvalid, Rawaq.Domain.Operations.Team.Create(Team(["خالد", " "])).Error);
        Assert.Equal(TeamErrors.MemberInvalid, Rawaq.Domain.Operations.Team.Create(Team([.. Enumerable.Range(1, 21).Select(i => "عضو " + i)])).Error);
        Assert.Equal(TeamErrors.NameInvalid, Rawaq.Domain.Operations.Team.Create(Team(name: "")).Error);
        Assert.Equal(TeamErrors.KindInvalid, Rawaq.Domain.Operations.Team.Create(Team(kind: null)).Error);
    }

    [Fact]
    public void An_edit_replaces_the_members_in_place_and_drops_the_extra_ones()
    {
        var team = Rawaq.Domain.Operations.Team.Create(Team(["أ", "ب", "ج"])).Value;
        var now = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

        Assert.True(team.Update(Team(["س", "ص"]), now, null).IsSuccess);

        Assert.Equal(["س", "ص"], team.Members.OrderBy(m => m.Position).Select(m => m.Name));
        Assert.Equal([1, 2], team.Members.OrderBy(m => m.Position).Select(m => (int)m.Position));

        Assert.True(team.Update(Team(["س", "ص", "ع", "غ"]), now, null).IsSuccess);
        Assert.Equal(4, team.Members.Count);
    }
}

using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

/// <summary>Part 27: the tracking token of an order, the timeline of the public page and the lookup rules.</summary>
public sealed class TrackingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 13);

    private static Order NewOrder() =>
        Order.Create("ORD-2026-00001", new OrderDraft(Guid.NewGuid(), "حولي", Today.AddDays(20), null, [new OrderItemDraft(null, Guid.NewGuid(), 2, 50m, "white", 90, 210)]), Today, Now).Value;

    [Fact]
    public void A_new_order_has_a_32_hex_tracking_token_and_a_new_link_replaces_it_and_revoking_clears_it()
    {
        var order = NewOrder();
        var first = order.TrackingToken;

        Assert.Matches("^[0-9a-f]{32}$", first);
        Assert.NotEqual(first, NewOrder().TrackingToken);

        order.RegenerateTracking(Now, null);
        Assert.Matches("^[0-9a-f]{32}$", order.TrackingToken);
        Assert.NotEqual(first, order.TrackingToken);

        order.RevokeTracking(Now, null);
        Assert.Null(order.TrackingToken);
    }

    [Fact]
    public void The_timeline_dates_each_reached_step_and_a_jumped_step_is_done_without_a_day()
    {
        var d1 = Today.AddDays(1);
        var d3 = Today.AddDays(5);
        var steps = TrackingTimeline.Build(3, Today, [new StageCrossing(0, 1, d1), new StageCrossing(1, 3, d3)]);

        Assert.Equal(["measure", "production", "quality", "ready", "delivered", "installed"], steps.Select(s => s.Key));
        Assert.Equal(
            [TrackingStepStatus.Done, TrackingStepStatus.Done, TrackingStepStatus.Done, TrackingStepStatus.Current, TrackingStepStatus.Upcoming, TrackingStepStatus.Upcoming],
            steps.Select(s => s.Status));
        Assert.Equal([Today, d1, null, d3, null, null], steps.Select(s => s.On));
    }

    [Fact]
    public void The_timeline_takes_the_latest_crossing_after_a_step_back_and_the_last_stage_is_done()
    {
        var steps = TrackingTimeline.Build(5, Today, [
            new StageCrossing(0, 3, Today.AddDays(1)),
            new StageCrossing(3, 2, Today.AddDays(2)),
            new StageCrossing(2, 3, Today.AddDays(3)),
            new StageCrossing(3, 4, Today.AddDays(4)),
            new StageCrossing(4, 5, Today.AddDays(6)),
        ]);

        Assert.All(steps, s => Assert.Equal(TrackingStepStatus.Done, s.Status));
        Assert.Equal([Today, null, null, Today.AddDays(3), Today.AddDays(4), Today.AddDays(6)], steps.Select(s => s.On));
    }

    [Fact]
    public void An_old_order_with_no_history_shows_the_passed_steps_without_days()
    {
        var steps = TrackingTimeline.Build(2, Today, []);

        Assert.Equal([Today, null, null, null, null, null], steps.Select(s => s.On));
        Assert.Equal(TrackingStepStatus.Current, steps[2].Status);
    }

    [Theory]
    [InlineData("ORD-2026-00042", "ORD-2026-00042")]
    [InlineData(" ord-2026-00042 ", "ORD-2026-00042")]
    [InlineData("2026-00042", "ORD-2026-00042")]
    [InlineData("ORD-2026 - 00042", "ORD-2026-00042")]
    [InlineData("ORD-2026-123456", "ORD-2026-123456")]
    [InlineData("ORD-26-00042", null)]
    [InlineData("ORD-2026-42", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_lookup_cleans_the_order_number(string? typed, string? expected) => Assert.Equal(expected, TrackingRules.NormalizeOrderNo(typed));

    [Theory]
    [InlineData("Q-0002", "Q-0002")]
    [InlineData("q-0002", "Q-0002")]
    [InlineData(" Q 0002 ", "Q-0002")]
    [InlineData("Q0002", "Q-0002")]
    [InlineData("Q-12345", "Q-12345")]
    [InlineData("Q-002", null)]
    [InlineData("ORD-2026-00042", null)]
    [InlineData("0002", null)]
    [InlineData(null, null)]
    public void The_lookup_cleans_the_quote_number(string? typed, string? expected) => Assert.Equal(expected, TrackingRules.NormalizeQuoteNo(typed));

    [Theory]
    [InlineData("أحمد محمد العلي", "أحمد")]
    [InlineData("  شركة   الخليج ", "")]
    [InlineData("مؤسسة الواحة للمقاولات", "")]
    [InlineData("أبو سلطان العجمي", "أبو سلطان")]
    [InlineData("عبد الله المطيري", "عبد الله")]
    [InlineData("م. هدى الكندري", "م. هدى")]
    [InlineData("أبو", "أبو")]
    [InlineData("", "")]
    public void The_greeting_name_is_the_first_name_and_empty_for_a_company(string name, string expected) => Assert.Equal(expected, TrackingRules.FirstName(name));

    [Fact]
    public void A_lookup_phone_needs_eight_digits()
    {
        Assert.True(TrackingRules.IsLookupPhone("+965 9912 3456"));
        Assert.False(TrackingRules.IsLookupPhone("12345"));
        Assert.False(TrackingRules.IsLookupPhone(null));
    }
}

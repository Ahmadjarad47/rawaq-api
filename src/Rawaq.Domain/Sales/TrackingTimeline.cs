namespace Rawaq.Domain.Sales;

/// <summary>
/// Part 27 R5: the six steps of the public tracking page. A step at or below the current stage is passed (the current one is <c>current</c>, except the last stage, which is simply done); the others are ahead.
/// Step 0 is dated by the order date. Step <c>s</c> above 0 takes the day of the latest change that went up to exactly <c>s</c>; when the latest change that went up past <c>s</c> jumped over it, the step is
/// passed without a day.
/// </summary>
public static class TrackingTimeline
{
    public static IReadOnlyList<TrackingStep> Build(int stage, DateOnly orderedOn, IEnumerable<StageCrossing> changesInOrder)
    {
        var changes = changesInOrder.ToList();
        var steps = new List<TrackingStep>(OrderStages.Count);
        for (var s = 0; s < OrderStages.Count; s++)
        {
            var status = s < stage || (s == stage && stage == OrderStages.Installed) ? TrackingStepStatus.Done
                : s == stage ? TrackingStepStatus.Current
                : TrackingStepStatus.Upcoming;
            DateOnly? on = null;
            if (s == OrderStages.Measure)
            {
                on = orderedOn;
            }
            else if (status != TrackingStepStatus.Upcoming)
            {
                var step = s;
                var crossing = changes.LastOrDefault(c => c.From < step && c.To >= step);
                on = crossing is not null && crossing.To == step ? crossing.On : null;
            }

            steps.Add(new TrackingStep(s, OrderStages.Key(s), status, on));
        }

        return steps;
    }
}

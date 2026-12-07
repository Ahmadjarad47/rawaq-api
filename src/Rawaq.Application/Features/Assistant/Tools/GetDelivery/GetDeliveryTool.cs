using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Delivery.Queries.GetDelivery;
using Rawaq.Application.Features.Operations.Jobs.Queries.GetJobs;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetDelivery;

/// <summary>T15: delivery and installation (<c>GetDeliveryQuery</c> + <c>GetJobsQuery</c>), without addresses (R10).</summary>
internal sealed class GetDeliveryTool : AssistantTool
{
    public override string Name => "get_delivery";

    public override string Description =>
        "Delivery and installation jobs: today's KPIs (jobs today, this week, failed, open) and the jobs scheduled from..to (at most 62 days) " +
        "with date, order, customer, kind (delivery or installation), time window and status (planned, on-the-way, done, failed), plus counts by status.";

    public override string Label => "عم إقرأ جدول التسليم والتركيب…";

    public override IReadOnlyList<string> Permissions => [P.DeliveryView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("from", ToolSchema.Date("First job date, inclusive.")),
        ("to", ToolSchema.Date("Last job date, inclusive.")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: true, maxDays: GetJobsQuery.MaxDays);
        if (!read.IsValid || range is not { } r)
        {
            return read.Failure;
        }

        var kpis = await AskAsync(context, new GetDeliveryQuery(context.Today), cancellationToken);
        if (kpis.IsFailure)
        {
            return ToolOutcome.FromError(kpis.Error);
        }

        var jobs = await AskAsync(context, new GetJobsQuery(null, r.From, r.To, null, null, null), cancellationToken);
        if (jobs.IsFailure)
        {
            return ToolOutcome.FromError(jobs.Error);
        }

        return ToolOutcome.Data(new
        {
            kpis = kpis.Value,
            byStatus = jobs.Value.GroupBy(j => ToolText.Kebab(j.Status)).ToDictionary(g => g.Key, g => g.Count()),
            jobs = jobs.Value.Take(50).Select(j => new
            {
                j.Date,
                j.OrderNo,
                j.CustomerName,
                kind = ToolText.Kebab(j.Kind),
                window = ToolText.Kebab(j.Window),
                status = ToolText.Kebab(j.Status),
            }),
        });
    }
}

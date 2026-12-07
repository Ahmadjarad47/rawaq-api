using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Insights.Quality.Queries.GetQuality;
using Rawaq.Application.Features.Operations.Quality.Queries.GetQualityQueue;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetQuality;

/// <summary>T14: quality KPIs, defect Pareto and the inspection queue (<c>GetQualityQuery</c> + <c>GetQualityQueueQuery</c>).</summary>
internal sealed class GetQualityTool : AssistantTool
{
    public override string Name => "get_quality";

    public override string Description =>
        "Quality control: inspections in a period (or all time when from/to are null) with first-pass yield %, passes, reworks and rejects, the defects ranked (Pareto) " +
        "by check item, and the orders waiting for inspection now.";

    public override string Label => "عم إقرأ مؤشرات الجودة…";

    public override IReadOnlyList<string> Permissions => [P.QualityView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("from", ToolSchema.NullableDate("First inspection date, inclusive.")),
        ("to", ToolSchema.NullableDate("Last inspection date, inclusive.")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: false);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var quality = await AskAsync(context, new GetQualityQuery(range?.From, range?.To), cancellationToken);
        if (quality.IsFailure)
        {
            return ToolOutcome.FromError(quality.Error);
        }

        var queue = await AskAsync(context, new GetQualityQueueQuery(), cancellationToken);
        if (queue.IsFailure)
        {
            return ToolOutcome.FromError(queue.Error);
        }

        return ToolOutcome.Data(new
        {
            kpis = quality.Value.Kpis,
            pareto = quality.Value.Pareto.Take(15).Select(p => new { item = p.Ar, p.Category, p.Count, p.Pct }),
            waitingForInspection = queue.Value.Take(20).Select(q => new { q.OrderNo, q.CustomerName, q.Doors, q.DueDate, q.Rejects }),
        });
    }
}

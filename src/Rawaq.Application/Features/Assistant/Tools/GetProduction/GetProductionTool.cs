using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Operations.Production.Queries.GetProductionLoad;
using Rawaq.Application.Features.Operations.Production.Queries.GetProductionQueue;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetProduction;

/// <summary>T13: the production queue and the station load (<c>GetProductionQueueQuery</c> + <c>GetProductionLoadQuery</c>).</summary>
internal sealed class GetProductionTool : AssistantTool
{
    public override string Name => "get_production";

    public override string Description =>
        "The factory floor: daily capacity (doors/day), the production queue in planned order (order, doors, stage, due date, planned start and estimated finish date, days late by plan, progress %) " +
        "and the planned load of each station per day for the next N days (load vs capacity, overloaded days). Use it for 'when will orders be ready' and bottleneck questions.";

    public override string Label => "عم إقرأ خطة الإنتاج…";

    public override IReadOnlyList<string> Permissions => [P.ProductionView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(("days", ToolSchema.NullableInteger("Days of station load to return, 1..60 (default 14).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var days = read.Number("days", 1, GetProductionLoadQuery.MaxDays);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var queue = await AskAsync(context, new GetProductionQueueQuery(), cancellationToken);
        if (queue.IsFailure)
        {
            return ToolOutcome.FromError(queue.Error);
        }

        var load = await AskAsync(context, new GetProductionLoadQuery(context.Today, days), cancellationToken);
        if (load.IsFailure)
        {
            return ToolOutcome.FromError(load.Error);
        }

        return ToolOutcome.Data(new
        {
            capacityDoorsPerDay = queue.Value.Capacity,
            queue.Value.FirstWorkDay,
            ordersInQueue = queue.Value.Rows.Count,
            queue = queue.Value.Rows.Take(25).Select(q => new { q.OrderNo, q.CustomerName, q.Doors, q.Stage, q.DueDate, q.StartDate, q.EtaDate, q.LateByDays, q.Progress }),
            stations = load.Value.Stations.Select(s => new
            {
                station = s.Station.Name,
                kind = ToolText.Kebab(s.Station.Kind),
                s.Station.DoorsPerDay,
                overloadedDays = s.Days.Count(d => d.Over),
                days = s.Days.Select(d => new { d.Date, d.Planned, d.Capacity, d.Pct }),
            }),
        });
    }
}

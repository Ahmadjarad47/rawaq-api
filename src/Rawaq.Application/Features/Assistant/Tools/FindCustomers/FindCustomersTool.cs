using System.Text.Json;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Crm.Customers.Queries.GetCustomers;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.FindCustomers;

/// <summary>T12: customers with their all-time order totals (<c>GetCustomersQuery</c>), without phone or email (R10).</summary>
internal sealed class FindCustomersTool : AssistantTool
{
    public override string Name => "find_customers";

    public override string Description =>
        "Active customers with their all-time order count, order total, paid and outstanding (KWD), optionally filtered by a name query and sorted by " +
        "total (best customers), outstanding (who owes most), orders or created (newest customers). For a period use get_sales with group_by customer.";

    public override string Label => "عم إقرأ العملاء…";

    public override IReadOnlyList<string> Permissions => [P.CustomersView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("query", ToolSchema.NullableText("Customer name.")),
        ("sort", ToolSchema.NullableChoice("Sort order, largest first.", "total", "outstanding", "orders", "created")),
        ("limit", ToolSchema.NullableInteger("Customers to list, 1..50 (default 15).")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var limit = read.Limit(15);
        if (!read.IsValid)
        {
            return read.Failure;
        }

        var sort = "-" + (read.Text("sort") ?? "total");
        var result = await AskAsync(context, new GetCustomersQuery(new CustomerFilter(read.Text("query"), null, "active", sort), 1, limit), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        return ToolOutcome.Data(new
        {
            total = result.Value.Total,
            rows = result.Value.Items.Select(c => new { c.Name, c.Type, c.City, c.Orders, c.Total, c.Paid, c.Outstanding, since = DateOnly.FromDateTime(c.CreatedAt.UtcDateTime) }),
        });
    }
}

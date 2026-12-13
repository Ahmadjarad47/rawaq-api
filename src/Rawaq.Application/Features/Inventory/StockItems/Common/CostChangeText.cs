using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The kebab-case text of a cost change source, as the database and the API write it.</summary>
internal static class CostChangeText
{
    public static string Of(CostChangeSource source) => source switch
    {
        CostChangeSource.PoReceive => "po-receive",
        CostChangeSource.Import => "import",
        _ => "manual",
    };
}

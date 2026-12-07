namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The <c>include</c> of the order list: a comma list of <c>items</c> and <c>payments</c> (spec 06 section 5). Anything else is invalid.</summary>
public readonly record struct OrderIncludes(bool Items, bool Payments)
{
    public static OrderIncludes None => default;

    /// <summary>Parses the query-string value (case-sensitive, blanks around a part ignored); null when a part is unknown.</summary>
    public static OrderIncludes? Parse(string? include)
    {
        if (string.IsNullOrWhiteSpace(include))
        {
            return None;
        }

        var items = false;
        var payments = false;
        foreach (var part in include.Split(',', StringSplitOptions.TrimEntries))
        {
            switch (part)
            {
                case "items":
                    items = true;
                    break;
                case "payments":
                    payments = true;
                    break;
                default:
                    return null;
            }
        }

        return new OrderIncludes(items, payments);
    }

    /// <summary>The same includes in a fixed spelling, for the cache key.</summary>
    public string Key => (Items ? "items" : string.Empty) + "," + (Payments ? "payments" : string.Empty);
}

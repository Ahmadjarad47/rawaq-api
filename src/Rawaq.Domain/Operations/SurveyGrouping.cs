using Rawaq.Domain.Sales;

namespace Rawaq.Domain.Operations;

/// <summary>
/// How the openings of a survey turn into quote lines and quotes (spec 21 R11 and R12). Pure: the handler prices the groups and writes the quotes.
/// </summary>
public static class SurveyGrouping
{
    /// <summary>
    /// R11: openings with the same product, colour, width, height and accessory set become one group whose quantity is the sum; the groups keep the order of their first opening. A group that would pass the
    /// quantity of a quote line (500) continues in a second line, so a huge survey still fits the line limit. The openings must all have a product and a colour (R10).
    /// </summary>
    public static IReadOnlyList<SurveyLineGroup> Group(IEnumerable<SurveyOpening> openings)
    {
        var groups = new List<Accumulator>();
        foreach (var opening in openings.OrderBy(o => o.Position))
        {
            var accessories = opening.AccessoryCodes?.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var key = string.Join('|', opening.ProductId, opening.Color, opening.Width, opening.Height, accessories is null ? "*" : string.Join(',', accessories));
            var open = groups.FindLast(g => g.Key == key && g.Qty + opening.Qty <= Quote.MaxQty);
            if (open is null)
            {
                open = new Accumulator(key, opening.ProductId!.Value, opening.Color!, opening.Width, opening.Height, accessories);
                groups.Add(open);
            }

            open.Members.Add(opening);
            open.Qty += opening.Qty;
        }

        return [.. groups.Select(g => new SurveyLineGroup(g.Product, g.Color, g.Width, g.Height, g.Accessories, g.Qty, g.Members))];
    }

    /// <summary>R12: the groups in chunks of at most <see cref="Quote.MaxLines"/> lines, in order; one chunk is one quote. A group is never split between two quotes.</summary>
    public static IReadOnlyList<IReadOnlyList<SurveyLineGroup>> Split(IReadOnlyList<SurveyLineGroup> groups) =>
        [.. groups.Chunk(Quote.MaxLines).Select(chunk => (IReadOnlyList<SurveyLineGroup>)chunk)];

    private sealed class Accumulator(string key, Guid product, string color, int width, int height, string[]? accessories)
    {
        public string Key { get; } = key;

        public Guid Product { get; } = product;

        public string Color { get; } = color;

        public int Width { get; } = width;

        public int Height { get; } = height;

        public string[]? Accessories { get; } = accessories;

        public List<SurveyOpening> Members { get; } = [];

        public int Qty { get; set; }
    }
}

namespace Rawaq.Domain.Sales;

/// <summary>
/// The door price rules, ported exactly from the front end (<c>domain/quotes/pricing.ts</c>, spec 05 R7): the size factor is
/// <c>max(1, area / default area) ^ 0.8</c> (a smaller door costs the base price) and the scaled price is rounded to the nearest 0.5 KWD.
/// The server is the only place a price is decided; the browser's numbers are ignored.
/// </summary>
public static class QuotePricing
{
    /// <summary>Rounds to the nearest 0.5 (halves go up, like <c>Math.round(n * 2) / 2</c>).</summary>
    public static decimal RoundHalf(double value) => (decimal)(Math.Round(value * 2, MidpointRounding.AwayFromZero) / 2);

    public static double SizeFactor(int width, int height, int defaultWidth, int defaultHeight) =>
        Math.Pow(Math.Max(1.0, (double)width * height / ((double)defaultWidth * defaultHeight)), 0.8);

    /// <summary>R7: <c>roundHalf(price * sizeFactor)</c>.</summary>
    public static decimal ScaledUnitPrice(decimal price, int width, int height, int defaultWidth, int defaultHeight) =>
        RoundHalf((double)price * SizeFactor(width, height, defaultWidth, defaultHeight));

    /// <summary>R9: <c>(unit price + accessories per door) * qty</c>.</summary>
    public static decimal LineTotal(decimal unitPrice, decimal accessoriesPerDoor, int qty) => (unitPrice + accessoriesPerDoor) * qty;
}

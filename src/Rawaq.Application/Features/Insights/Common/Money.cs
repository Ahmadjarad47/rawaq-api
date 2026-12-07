namespace Rawaq.Application.Features.Insights.Common;

/// <summary>R18: amounts in the reports are rounded to three decimals (like the front end), percentages to one; ties go away from zero (JavaScript <c>Math.round</c> on positives).</summary>
internal static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);

    public static decimal Percent(decimal numerator, decimal denominator) =>
        denominator == 0 ? 0 : Math.Round(numerator / denominator * 100, 1, MidpointRounding.AwayFromZero);

    /// <summary>A whole percentage, <c>Math.round(n / d * 100)</c>.</summary>
    public static int WholePercent(decimal numerator, decimal denominator) =>
        denominator == 0 ? 0 : (int)Math.Round(numerator / denominator * 100, MidpointRounding.AwayFromZero);
}

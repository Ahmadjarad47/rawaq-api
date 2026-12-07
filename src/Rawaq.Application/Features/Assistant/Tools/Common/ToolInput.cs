using System.Globalization;
using System.Text.Json;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>
/// Reads and checks a tool input (R9). Strict mode already guarantees the shape; this checks the values the schema cannot express (dates, ranges, limits)
/// and collects Arabic messages the model can act on.
/// </summary>
public sealed class ToolInput(JsonElement input)
{
    public const int MaxRangeDays = 731;
    public const int MaxLimit = 50;

    private readonly List<string> _errors = [];

    public bool IsValid => _errors.Count == 0;

    public ToolOutcome Failure => ToolOutcome.Invalid(string.Join(" ", _errors));

    public string? Text(string name)
    {
        var value = Property(name);
        return value is { ValueKind: JsonValueKind.String } v && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString()!.Trim() : null;
    }

    public DateOnly? Date(string name, bool required)
    {
        var text = Text(name);
        if (text is null)
        {
            if (required)
            {
                _errors.Add($"الحقل {name} مطلوب بصيغة YYYY-MM-DD.");
            }

            return null;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        _errors.Add($"الحقل {name} لازم يكون تاريخ بصيغة YYYY-MM-DD.");
        return null;
    }

    public int? Number(string name, int min, int max)
    {
        var value = Property(name);
        if (value is not { ValueKind: JsonValueKind.Number } v)
        {
            return null;
        }

        if (v.TryGetInt32(out var n) && n >= min && n <= max)
        {
            return n;
        }

        _errors.Add($"الحقل {name} من {min} إلى {max}.");
        return null;
    }

    public int Limit(int fallback) => Number("limit", 1, MaxLimit) ?? fallback;

    /// <summary>R9: <c>from ≤ to</c> and at most <paramref name="maxDays"/> days.</summary>
    public (DateOnly From, DateOnly To)? Range(bool required, int maxDays = MaxRangeDays)
    {
        var from = Date("from", required);
        var to = Date("to", required);
        if (from is null && to is null)
        {
            return null;
        }

        if (from is null || to is null)
        {
            _errors.Add("لازم from وto سوا.");
            return null;
        }

        if (from > to)
        {
            _errors.Add("from لازم يكون قبل to أو مساوي إلو.");
            return null;
        }

        if (to.Value.DayNumber - from.Value.DayNumber >= maxDays)
        {
            _errors.Add($"المدى الأقصى {maxDays} يوم؛ قسّم الفترة.");
            return null;
        }

        return (from.Value, to.Value);
    }

    private JsonElement? Property(string name) =>
        input.ValueKind == JsonValueKind.Object && input.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;
}

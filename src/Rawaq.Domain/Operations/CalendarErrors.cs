using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Delivery calendar errors (spec 16).</summary>
public static class CalendarErrors
{
    /// <summary>R5.</summary>
    public static readonly Error RangeInvalid = Error.Validation("Calendar.RangeInvalid", "أرسل from وto معاً، from لا يتجاوز to، والفترة حتى 42 يوماً.");
}

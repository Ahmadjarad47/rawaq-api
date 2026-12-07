using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>The result of a tool call: JSON for the model, or an Arabic error it can read and correct (R9); <see cref="Denied"/> marks a missing permission.</summary>
public sealed record ToolOutcome(string Content, bool IsError, bool Denied)
{
    public static ToolOutcome Data(object value) => new(ToolJson.Serialize(value), false, false);

    public static ToolOutcome Invalid(string message) => new(message, true, false);

    public static ToolOutcome FromError(Error error) => new(error.Description, true, error.Type == ErrorType.Forbidden);

    public static ToolOutcome NotAllowed(string permission) =>
        new($"ما عندك صلاحية ({permission}) لهالمعلومات. قول للمستخدم إنو ما بيقدر يشوفها بصلاحياته الحالية.", true, true);
}

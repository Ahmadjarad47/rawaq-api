using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Features.Assistant.Tools.Common;

namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>
/// The tools of the assistant (section 3): the model is only offered the ones the user holds every permission of, in a fixed (alphabetical) order so the
/// cached prefix stays the same for everyone with the same permissions.
/// </summary>
public sealed class ToolCatalog(IEnumerable<IAssistantTool> tools)
{
    private readonly IReadOnlyList<IAssistantTool> _all = [.. tools.OrderBy(t => t.Name, StringComparer.Ordinal)];

    public IReadOnlyList<IAssistantTool> All => _all;

    public IReadOnlyList<IAssistantTool> For(UserAccess access) => [.. _all.Where(t => t.Permissions.All(access.Has))];

    public IAssistantTool? Find(string name) => _all.FirstOrDefault(t => t.Name == name);

    public static ModelToolDefinition Definition(IAssistantTool tool) => new(tool.Name, tool.Description, tool.InputSchema);

    /// <summary>
    /// The stored turns to replay, with the raw result of every tool call the user may no longer make (a permission removed since) replaced by a short
    /// error: the model is not handed data the user can no longer read. The rest stays exactly as stored.
    /// </summary>
    public List<ModelMessage> WithoutWithdrawnResults(IEnumerable<ModelMessage> history, UserAccess access)
    {
        var turns = history.ToList();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var use in turns.SelectMany(m => m.Content.OfType<ToolUseBlock>()))
        {
            names.TryAdd(use.Id, use.Name);
        }

        bool Withdrawn(ToolResultBlock result) =>
            names.TryGetValue(result.ToolUseId, out var name) && (Find(name) is not { } tool || !tool.Permissions.All(access.Has));

        return [.. turns.Select(m => m.Content.Any(b => b is ToolResultBlock r && Withdrawn(r))
            ? m with { Content = [.. m.Content.Select(b => b is ToolResultBlock r && Withdrawn(r) ? r with { Content = WithdrawnResult, IsError = true } : b)] }
            : m)];
    }

    /// <summary>What replaces a replayed tool result the user no longer has the permission for.</summary>
    public const string WithdrawnResult = "هالنتيجة ما عادت متاحة: صلاحيات المستخدم تغيّرت. لا تعتمد عليها ولا تعيد أرقامها.";
}

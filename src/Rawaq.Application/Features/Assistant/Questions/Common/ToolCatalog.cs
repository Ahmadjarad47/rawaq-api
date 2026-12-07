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
}

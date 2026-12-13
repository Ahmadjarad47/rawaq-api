namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>The advisory lock key of a contract project, taken by every project command so two of them never run at once on the same project.</summary>
internal static class ProjectLocks
{
    public static string For(Guid projectId) => "project:" + projectId.ToString("N");
}

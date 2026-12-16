namespace Rawaq.Domain.Catalog.Media;

/// <summary>
/// R9: what <see cref="GlbInspector"/> read from a GLB that passed. <see cref="MaterialNames"/> holds the names the file gives
/// (a material without a name is counted in <see cref="Materials"/> but has no entry).
/// </summary>
public sealed record GlbInfo(int Triangles, int Nodes, int Materials, IReadOnlyList<string> MaterialNames, IReadOnlyList<GlbImage> Images);

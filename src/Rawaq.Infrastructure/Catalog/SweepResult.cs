namespace Rawaq.Infrastructure.Catalog;

/// <summary>One run of <see cref="CatalogMediaSweeper"/>: the soft-deleted media rows purged and the orphan keys deleted from the store.</summary>
public sealed record SweepResult(int Purged, int Orphans);

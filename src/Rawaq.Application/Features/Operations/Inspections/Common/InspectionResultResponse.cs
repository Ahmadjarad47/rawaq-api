namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>A checked item of a saved inspection with its labels (the lookup keeps the labels of stopped items, so old inspections stay readable).</summary>
public sealed record InspectionResultResponse(string ItemCode, string Ar, string En, string? Category, bool Pass, string? Note);

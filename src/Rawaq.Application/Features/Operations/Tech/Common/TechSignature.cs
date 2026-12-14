namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>The live customer signature of a job or a visit (spec 15): who signed and when.</summary>
public sealed record TechSignature(string Name, DateTimeOffset SignedAt);

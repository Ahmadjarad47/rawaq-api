namespace Rawaq.Domain.MasterData;

/// <summary>The business key of a lookup: its kind and code (what other tables store and what usage counters are asked about).</summary>
public readonly record struct LookupRef(string Kind, string Code);

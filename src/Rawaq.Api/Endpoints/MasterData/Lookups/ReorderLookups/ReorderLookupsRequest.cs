namespace Rawaq.Api.Endpoints.MasterData.Lookups.ReorderLookups;

/// <summary><c>ids</c> are the lookup ids of one <c>kind</c> in the wanted order.</summary>
public sealed record ReorderLookupsRequest(string Kind, IReadOnlyList<Guid> Ids);

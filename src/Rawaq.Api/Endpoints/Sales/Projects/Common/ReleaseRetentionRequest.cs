namespace Rawaq.Api.Endpoints.Sales.Projects.Common;

/// <summary>The body of the retention release: the date (not in the future) and <c>early</c> to release before the due date.</summary>
public sealed record ReleaseRetentionRequest(DateOnly? On, bool? Early);

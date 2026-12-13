namespace Rawaq.Api.Endpoints.Sales.Projects.Common;

/// <summary>
/// The body of create and edit of a contract project. <c>retentionPercent</c> is 0..20 with two decimals (missing: the customer's default on create, the current value on edit),
/// <c>retentionMonths</c> 0..36 (missing: 12 on create, the current value on edit). <c>name</c> is 2..120 characters, <c>site</c> 2..200, <c>notes</c> up to 500.
/// </summary>
public sealed record ProjectRequest(Guid CustomerId, string? Name, string? Site, decimal? RetentionPercent, int? RetentionMonths, DateOnly? ExpectedHandover, string? Notes);

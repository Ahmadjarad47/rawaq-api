namespace Rawaq.Api.Endpoints.Inventory.Vouchers.Common;

/// <summary>The optional body of an issue: who releases the materials (the signed-in user's name when empty).</summary>
public sealed record IssueVoucherRequest(string? IssuedBy);

using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.Common;

/// <summary>
/// The body of a create and an edit of a voucher: the order (optional), the business date, a note and the lines (<c>itemId</c>, <c>qty</c>; the same item twice is merged). <c>issueNow</c> and <c>issuedBy</c>
/// are for a create only (save and issue in one step, needs <c>vouchers.edit</c> too).
/// </summary>
public sealed record VoucherRequest(Guid? OrderId, DateOnly? Date, string? Note, IReadOnlyList<VoucherLineInput>? Lines, bool? IssueNow, string? IssuedBy);

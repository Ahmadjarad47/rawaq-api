namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>What a create and an edit of a voucher have in common, as the client sent it (nullable where a missing value is a field error).</summary>
public interface IVoucherDraftCommand
{
    Guid? OrderId { get; }

    DateOnly? Date { get; }

    string? Note { get; }

    IReadOnlyList<VoucherLineInput>? Lines { get; }
}

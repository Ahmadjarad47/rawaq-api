namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>The key of the transaction lock every command on one voucher takes, so they run one after the other (the stock rows are locked after it, in id order).</summary>
internal static class VoucherLocks
{
    public static string For(Guid voucherId) => "voucher:" + voucherId;
}

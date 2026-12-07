namespace Rawaq.Domain.Inventory;

/// <summary>Issue voucher state (kebab-case text): a draft is edited and issued, an issued one is cancelled with compensating moves, a cancelled one is final.</summary>
public enum VoucherStatus
{
    Draft = 0,
    Issued = 1,
    Cancelled = 2,
}

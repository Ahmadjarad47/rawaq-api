namespace Rawaq.Application.Abstractions.Documents;

/// <summary>A proforma before the invoice is issued (R4), the issued invoice, or an issued one whose order was cancelled (R5, stamped).</summary>
public enum InvoiceKind
{
    Proforma = 0,
    Issued = 1,
    Cancelled = 2,
}

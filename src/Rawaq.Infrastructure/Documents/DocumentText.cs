using System.Globalization;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// Every printed word of the invoice and the receipt in one language (spec 13 section 6), and the one way money, dates and company fields are written:
/// money with three decimals, dates <c>yyyy/MM/dd</c>, Western digits in both languages (decision 7).
/// </summary>
internal sealed class DocumentText
{
    private DocumentText(bool arabic) => Arabic = arabic;

    public static DocumentText For(DocumentLanguage language) => language == DocumentLanguage.Ar ? ArabicText : EnglishText;

    private static readonly DocumentText ArabicText = new(true)
    {
        Invoice = "فاتورة",
        Proforma = "فاتورة مبدئية",
        ProformaMark = "مبدئية",
        CancelledMark = "ملغاة",
        ProformaNote = "فاتورة مبدئية بدون رقم رسمي، يصدر الرقم عند اعتماد الفاتورة.",
        BillTo = "فاتورة إلى",
        OrderDetails = "تفاصيل الطلب",
        Phone = "التلفون",
        Site = "الموقع",
        Stage = "المرحلة",
        Doors = "عدد الأبواب",
        OrderDate = "تاريخ الطلب",
        IssueDate = "تاريخ الإصدار",
        DueDate = "تاريخ الاستحقاق",
        OrderNo = "رقم الطلب",
        Product = "المنتج",
        Quantity = "الكمية",
        UnitPrice = "سعر الوحدة",
        LineTotal = "الإجمالي",
        Payments = "الدفعات المستلمة",
        Date = "التاريخ",
        Method = "الطريقة",
        ReceiptNo = "الإيصال",
        Amount = "المبلغ",
        Total = "المجموع",
        Paid = "المدفوع",
        Remaining = "المتبقي",
        PaidInFull = "مدفوعة بالكامل",
        Page = "صفحة",
        Of = "من",
        Whatsapp = "واتساب",
        CommercialRegister = "سجل تجاري",
        Currency = "د.ك",
        Centimeters = "سم",
        Receipt = "إيصال قبض",
        ReceivedFrom = "استلمنا من السيد/ة",
        On = "بتاريخ",
        AmountInWords = "المبلغ بالكلمات",
        PaymentMethod = "طريقة الدفع",
        ForOrder = "عن الطلب",
        InvoiceNo = "الفاتورة",
        RemainingAfter = "المتبقي بعد الدفعة",
        ReceiverSignature = "توقيع المستلم",
        CompanySeal = "ختم الشركة",
        Statement = "كشف حساب",
        Period = "الفترة",
        Customer = "العميل",
        Project = "المشروع",
        CustomerType = "النوع",
        PaymentTerms = "أيام الدفع",
        Days = "يوم",
        ProjectNo = "رقم المشروع",
        ProjectSite = "الموقع",
        ProjectStatus = "الحالة",
        RetentionPercent = "نسبة الحجز",
        Invoiced = "المفوتر",
        Retention = "المحتجز",
        DueNow = "المستحق الآن",
        Reference = "المرجع",
        Description = "البيان",
        Debit = "مدين",
        Credit = "دائن",
        Balance = "الرصيد",
        OpeningBalance = "رصيد أول المدة",
        ClosingBalance = "الرصيد الختامي",
        BroughtForward = "الرصيد المنقول",
        InvoiceLine = "فاتورة",
        PaymentLine = "دفعة",
        RetentionReleaseLine = "فك محتجزات",
        Uninvoiced = "طلبات غير مفوترة",
        UninvoicedNote = "دفعات هذه الطلبات محسوبة دائن، ولا مدين مقابلها قبل إصدار الفاتورة.",
        StatementNote = "يرجى مراجعة الكشف خلال 15 يوماً من تاريخ الإصدار.",
        NoMovements = "لا توجد حركات في هذه الفترة.",
        Movements = "الحركات",
        Summary = "الملخص",
        TypeColumn = "النوع",
        PhaseColumn = "المرحلة",
        OrdersCount = "الطلب",
    };

    private static readonly DocumentText EnglishText = new(false)
    {
        Invoice = "Invoice",
        Proforma = "Proforma invoice",
        ProformaMark = "PROFORMA",
        CancelledMark = "CANCELLED",
        ProformaNote = "Proforma invoice without an official number; the number is given when the invoice is issued.",
        BillTo = "BILL TO",
        OrderDetails = "ORDER DETAILS",
        Phone = "Phone",
        Site = "Site",
        Stage = "Stage",
        Doors = "Doors",
        OrderDate = "Order date",
        IssueDate = "Issue date",
        DueDate = "Due date",
        OrderNo = "Order no.",
        Product = "Product",
        Quantity = "Qty",
        UnitPrice = "Unit price",
        LineTotal = "Total",
        Payments = "Payments received",
        Date = "Date",
        Method = "Method",
        ReceiptNo = "Receipt",
        Amount = "Amount",
        Total = "Total",
        Paid = "Paid",
        Remaining = "Balance due",
        PaidInFull = "Paid in full",
        Page = "Page",
        Of = "of",
        Whatsapp = "WhatsApp",
        CommercialRegister = "Commercial reg.",
        Currency = "KWD",
        Centimeters = "cm",
        Receipt = "Payment receipt",
        ReceivedFrom = "Received from Mr/Ms",
        On = "on",
        AmountInWords = "Amount in words",
        PaymentMethod = "Payment method",
        ForOrder = "For order",
        InvoiceNo = "Invoice",
        RemainingAfter = "Balance after payment",
        ReceiverSignature = "Receiver signature",
        CompanySeal = "Company seal",
        Statement = "Account statement",
        Period = "Period",
        Customer = "CUSTOMER",
        Project = "PROJECT",
        CustomerType = "Type",
        PaymentTerms = "Payment terms",
        Days = "days",
        ProjectNo = "Project no.",
        ProjectSite = "Site",
        ProjectStatus = "Status",
        RetentionPercent = "Retention",
        Invoiced = "Invoiced",
        Retention = "Retention held",
        DueNow = "Due now",
        Reference = "Reference",
        Description = "Description",
        Debit = "Debit",
        Credit = "Credit",
        Balance = "Balance",
        OpeningBalance = "Opening balance",
        ClosingBalance = "Closing balance",
        BroughtForward = "Balance brought forward",
        InvoiceLine = "Invoice",
        PaymentLine = "Payment",
        RetentionReleaseLine = "Retention release",
        Uninvoiced = "Orders not invoiced yet",
        UninvoicedNote = "Payments on these orders count as credit; no debit stands against them until the invoice is issued.",
        StatementNote = "Please review this statement within 15 days of the issue date.",
        NoMovements = "No movements in this period.",
        Movements = "Movements",
        Summary = "Summary",
        TypeColumn = "Type",
        PhaseColumn = "Phase",
        OrdersCount = "Order",
    };

    public bool Arabic { get; }

    public required string Invoice { get; init; }

    public required string Proforma { get; init; }

    public required string ProformaMark { get; init; }

    public required string CancelledMark { get; init; }

    public required string ProformaNote { get; init; }

    public required string BillTo { get; init; }

    public required string OrderDetails { get; init; }

    public required string Phone { get; init; }

    public required string Site { get; init; }

    public required string Stage { get; init; }

    public required string Doors { get; init; }

    public required string OrderDate { get; init; }

    public required string IssueDate { get; init; }

    public required string DueDate { get; init; }

    public required string OrderNo { get; init; }

    public required string Product { get; init; }

    public required string Quantity { get; init; }

    public required string UnitPrice { get; init; }

    public required string LineTotal { get; init; }

    public required string Payments { get; init; }

    public required string Date { get; init; }

    public required string Method { get; init; }

    public required string ReceiptNo { get; init; }

    public required string Amount { get; init; }

    public required string Total { get; init; }

    public required string Paid { get; init; }

    public required string Remaining { get; init; }

    public required string PaidInFull { get; init; }

    public required string Page { get; init; }

    public required string Of { get; init; }

    public required string Whatsapp { get; init; }

    public required string CommercialRegister { get; init; }

    public required string Currency { get; init; }

    public required string Centimeters { get; init; }

    public required string Receipt { get; init; }

    public required string ReceivedFrom { get; init; }

    public required string On { get; init; }

    public required string AmountInWords { get; init; }

    public required string PaymentMethod { get; init; }

    public required string ForOrder { get; init; }

    public required string InvoiceNo { get; init; }

    public required string RemainingAfter { get; init; }

    public required string ReceiverSignature { get; init; }

    public required string CompanySeal { get; init; }

    public required string Statement { get; init; }

    public required string Period { get; init; }

    public required string Customer { get; init; }

    public required string Project { get; init; }

    public required string CustomerType { get; init; }

    public required string PaymentTerms { get; init; }

    public required string Days { get; init; }

    public required string ProjectNo { get; init; }

    public required string ProjectSite { get; init; }

    public required string ProjectStatus { get; init; }

    public required string RetentionPercent { get; init; }

    public required string Invoiced { get; init; }

    public required string Retention { get; init; }

    public required string DueNow { get; init; }

    public required string Reference { get; init; }

    public required string Description { get; init; }

    public required string Debit { get; init; }

    public required string Credit { get; init; }

    public required string Balance { get; init; }

    public required string OpeningBalance { get; init; }

    public required string ClosingBalance { get; init; }

    public required string BroughtForward { get; init; }

    public required string InvoiceLine { get; init; }

    public required string PaymentLine { get; init; }

    public required string RetentionReleaseLine { get; init; }

    public required string Uninvoiced { get; init; }

    public required string UninvoicedNote { get; init; }

    public required string StatementNote { get; init; }

    public required string NoMovements { get; init; }

    public required string Movements { get; init; }

    public required string Summary { get; init; }

    public required string TypeColumn { get; init; }

    public required string PhaseColumn { get; init; }

    public required string OrdersCount { get; init; }

    public string ProjectStatusName(Rawaq.Domain.Sales.ProjectStatus status) => status switch
    {
        Rawaq.Domain.Sales.ProjectStatus.Active => Arabic ? "نشط" : "Active",
        Rawaq.Domain.Sales.ProjectStatus.HandedOver => Arabic ? "مُسلَّم" : "Handed over",
        _ => Arabic ? "مغلق" : "Closed",
    };

    public string MethodName(Rawaq.Domain.Sales.PaymentMethod method) => method switch
    {
        Rawaq.Domain.Sales.PaymentMethod.Cash => Arabic ? "نقداً" : "Cash",
        Rawaq.Domain.Sales.PaymentMethod.Knet => Arabic ? "كي نت" : "KNET",
        Rawaq.Domain.Sales.PaymentMethod.Transfer => Arabic ? "تحويل بنكي" : "Bank transfer",
        _ => Arabic ? "شيك" : "Cheque",
    };

    public string StageName(int stage) => Arabic ? Rawaq.Domain.Sales.OrderStages.Name(stage).Ar : Rawaq.Domain.Sales.OrderStages.Name(stage).En;

    public string CompanyName(CompanyInfo company) => Arabic ? company.NameAr : company.NameEn;

    public string CompanyAddress(CompanyInfo company) => Arabic ? company.AddressAr : company.AddressEn;

    public string? CompanyNote(CompanyInfo company) => Arabic ? company.NoteAr : company.NoteEn;

    /// <summary>Three decimals with a thousands separator: <c>1,520.000</c>.</summary>
    public static string Money(decimal amount) => amount.ToString("#,##0.000", CultureInfo.InvariantCulture);

    /// <summary>Money followed by the currency. In Arabic a right-to-left mark leads, so the figure sits on the right and the currency to its left, as it reads.</summary>
    public string MoneyWithCurrency(decimal amount) => (Arabic ? "‏" : string.Empty) + Money(amount) + " " + Currency;

    /// <summary>Latin text (a phone number, an e-mail) kept in its own left-to-right run inside an Arabic line.</summary>
    public static string Ltr(string text) => "⁦" + text + "⁩";

    /// <summary><c>yyyy/MM/dd</c>.</summary>
    public static string DateText(DateOnly date) => date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
}

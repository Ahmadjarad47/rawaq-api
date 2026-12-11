using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>Every printed word of the survey sheet in one language (spec 21 section 6). Money never appears on it; sizes are centimetres, dates <c>yyyy/MM/dd</c>, Western digits.</summary>
internal sealed class SurveySheetText
{
    private SurveySheetText(bool arabic) => Arabic = arabic;

    public static SurveySheetText For(DocumentLanguage language) => language == DocumentLanguage.Ar ? ArabicText : EnglishText;

    private static readonly SurveySheetText ArabicText = new(true)
    {
        Title = "ورقة قياس",
        Customer = "العميل",
        Visit = "الزيارة",
        Phone = "التلفون",
        Address = "العنوان",
        City = "المدينة",
        VisitDate = "تاريخ الزيارة",
        Team = "الفريق",
        Surveyor = "الفني",
        Status = "الحالة",
        Openings = "عدد الفتحات",
        Doors = "مجموع الأبواب",
        Room = "الغرفة",
        Size = "العرض × الارتفاع (سم)",
        Wall = "الحيط",
        Direction = "الاتجاه",
        Product = "المنتج المقترح",
        Color = "اللون",
        Qty = "الكمية",
        Notes = "ملاحظات",
        OutOfRange = "خارج الحدود",
        Summary = "ملخص القياس",
        ByProduct = "حسب المنتج",
        NoProduct = "بدون منتج بعد",
        CustomerSignature = "توقيع العميل",
        SurveyorSignature = "توقيع الفني",
        FinalNote = "القياسات نهائية بعد توقيع العميل.",
        DraftMark = "مسودة",
        ConvertedTo = "تحوّل لعرض",
        Page = "صفحة",
        Of = "من",
        Whatsapp = "واتساب",
        CommercialRegister = "سجل تجاري",
        Centimeters = "سم",
        NotSet = "—",
    };

    private static readonly SurveySheetText EnglishText = new(false)
    {
        Title = "Site survey",
        Customer = "CUSTOMER",
        Visit = "VISIT",
        Phone = "Phone",
        Address = "Address",
        City = "City",
        VisitDate = "Visit date",
        Team = "Team",
        Surveyor = "Surveyor",
        Status = "Status",
        Openings = "Openings",
        Doors = "Doors",
        Room = "Room",
        Size = "Width × height (cm)",
        Wall = "Wall",
        Direction = "Opens",
        Product = "Suggested product",
        Color = "Color",
        Qty = "Qty",
        Notes = "Notes",
        OutOfRange = "Out of range",
        Summary = "Survey summary",
        ByProduct = "By product",
        NoProduct = "No product yet",
        CustomerSignature = "Customer signature",
        SurveyorSignature = "Surveyor signature",
        FinalNote = "The measurements are final once signed by the customer.",
        DraftMark = "DRAFT",
        ConvertedTo = "Converted to quote",
        Page = "Page",
        Of = "of",
        Whatsapp = "WhatsApp",
        CommercialRegister = "Commercial reg.",
        Centimeters = "cm",
        NotSet = "—",
    };

    public bool Arabic { get; }

    public required string Title { get; init; }

    public required string Customer { get; init; }

    public required string Visit { get; init; }

    public required string Phone { get; init; }

    public required string Address { get; init; }

    public required string City { get; init; }

    public required string VisitDate { get; init; }

    public required string Team { get; init; }

    public required string Surveyor { get; init; }

    public required string Status { get; init; }

    public required string Openings { get; init; }

    public required string Doors { get; init; }

    public required string Room { get; init; }

    public required string Size { get; init; }

    public required string Wall { get; init; }

    public required string Direction { get; init; }

    public required string Product { get; init; }

    public required string Color { get; init; }

    public required string Qty { get; init; }

    public required string Notes { get; init; }

    public required string OutOfRange { get; init; }

    public required string Summary { get; init; }

    public required string ByProduct { get; init; }

    public required string NoProduct { get; init; }

    public required string CustomerSignature { get; init; }

    public required string SurveyorSignature { get; init; }

    public required string FinalNote { get; init; }

    public required string DraftMark { get; init; }

    public required string ConvertedTo { get; init; }

    public required string Page { get; init; }

    public required string Of { get; init; }

    public required string Whatsapp { get; init; }

    public required string CommercialRegister { get; init; }

    public required string Centimeters { get; init; }

    public required string NotSet { get; init; }

    public string CompanyName(CompanyInfo company) => Arabic ? company.NameAr : company.NameEn;

    public string CompanyAddress(CompanyInfo company) => Arabic ? company.AddressAr : company.AddressEn;

    public string? CompanyNote(CompanyInfo company) => Arabic ? company.NoteAr : company.NoteEn;

    public string StatusName(SurveyStatus status) => status switch
    {
        SurveyStatus.Draft => Arabic ? "مسودة" : "Draft",
        SurveyStatus.Submitted => Arabic ? "مقدَّم" : "Submitted",
        SurveyStatus.Converted => Arabic ? "محوَّل" : "Converted",
        _ => Arabic ? "ملغى" : "Cancelled",
    };

    /// <summary>The way an opening swings or slides, in words (the icon beside it shows it in plan).</summary>
    public string DirectionName(OpeningDirection direction) => direction switch
    {
        OpeningDirection.LeftIn => Arabic ? "يسار للداخل" : "Left, inward",
        OpeningDirection.RightIn => Arabic ? "يمين للداخل" : "Right, inward",
        OpeningDirection.LeftOut => Arabic ? "يسار للخارج" : "Left, outward",
        OpeningDirection.RightOut => Arabic ? "يمين للخارج" : "Right, outward",
        OpeningDirection.Double => Arabic ? "جناحين" : "Double leaf",
        _ => Arabic ? "سحاب" : "Sliding",
    };
}

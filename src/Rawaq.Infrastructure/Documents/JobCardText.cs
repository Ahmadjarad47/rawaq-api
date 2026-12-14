using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>Every printed word of the QR job card and the day sheet in one language (spec 16 section 6). No money on them; sizes in centimetres, dates <c>yyyy/MM/dd</c>, Western digits.</summary>
internal sealed class JobCardText
{
    private static readonly JobCardText ArabicText = new(true)
    {
        DeliveryTitle = "بطاقة مهمة توصيل",
        InstallationTitle = "بطاقة مهمة تركيب",
        DaySheetTitle = "ورقة اليوم",
        Order = "الطلب",
        Date = "التاريخ",
        Window = "الفترة",
        Am = "صباحاً",
        Pm = "مساءً",
        Customer = "العميل",
        Job = "المهمة",
        Phone = "التلفون",
        Address = "العنوان",
        Kind = "النوع",
        Delivery = "توصيل",
        Installation = "تركيب",
        Service = "صيانة",
        Team = "الفريق",
        Members = "الأعضاء",
        Status = "الحالة",
        Planned = "مجدولة",
        OnTheWay = "في الطريق",
        Done = "منجزة",
        Failed = "فاشلة",
        Doors = "الأبواب",
        Model = "الموديل",
        Color = "اللون",
        Size = "المقاس (سم)",
        Qty = "الكمية",
        Units = "أكواد الأبواب",
        Total = "المجموع",
        Notes = "ملاحظات",
        OrderNotes = "ملاحظات الطلب",
        Checklist = "قائمة التحقق",
        DeliveryChecks =
        [
            "العدد مطابق للطلب",
            "الموديل واللون والمقاس مطابقين",
            "التغليف سليم وبدون خدوش",
            "الإكسسوارات والأقفال مسلّمة",
            "مكان التخزين بالموقع جاف وآمن",
            "صورة للأبواب عند التسليم",
        ],
        InstallationChecks =
        [
            "فحص الفتحة والحلق قبل البدء",
            "التركيب على الميزان والزوايا قائمة",
            "الفتح والإغلاق سلس بدون احتكاك",
            "الأقفال والمفصلات والمقابض مركّبة",
            "لصق ستيكر QR على حلق كل باب",
            "تنظيف الموقع وإزالة المخلفات",
            "شرح الاستعمال والضمان للعميل",
        ],
        CustomerSignature = "توقيع العميل",
        TechnicianSignature = "توقيع الفني",
        SignName = "الاسم",
        SignTime = "التاريخ والوقت",
        Received = "استلمت الأبواب المذكورة أعلاه بحالة سليمة.",
        Installed = "تم التركيب واستلمت الأبواب المذكورة أعلاه بحالة سليمة.",
        ScanHint = "امسح لفتح المهمة بتطبيق الفني",
        NoDoors = "لا بنود في الطلب.",
        Route = "مسار اليوم",
        Stops = "المهام",
        Load = "الحمل",
        Capacity = "الطاقة",
        OverBooked = "أكثر من طاقة الفريق",
        Reference = "الطلب / التذكرة",
        Check = "تم",
        Empty = "ما في مهام لهالفريق بهاليوم.",
        Page = "صفحة",
        Of = "من",
        Whatsapp = "واتساب",
        NotSet = "—",
    };

    private static readonly JobCardText EnglishText = new(false)
    {
        DeliveryTitle = "Delivery job card",
        InstallationTitle = "Installation job card",
        DaySheetTitle = "Day sheet",
        Order = "Order",
        Date = "Date",
        Window = "Window",
        Am = "Morning",
        Pm = "Afternoon",
        Customer = "CUSTOMER",
        Job = "JOB",
        Phone = "Phone",
        Address = "Address",
        Kind = "Type",
        Delivery = "Delivery",
        Installation = "Installation",
        Service = "Service",
        Team = "Team",
        Members = "Members",
        Status = "Status",
        Planned = "Planned",
        OnTheWay = "On the way",
        Done = "Done",
        Failed = "Failed",
        Doors = "DOORS",
        Model = "Model",
        Color = "Colour",
        Size = "Size (cm)",
        Qty = "Qty",
        Units = "Door codes",
        Total = "Total",
        Notes = "Notes",
        OrderNotes = "Order notes",
        Checklist = "CHECKLIST",
        DeliveryChecks =
        [
            "Quantities match the order",
            "Model, colour and size match",
            "Packaging intact, no scratches",
            "Hardware and locks handed over",
            "Storage on site dry and safe",
            "Photo of the doors on handover",
        ],
        InstallationChecks =
        [
            "Opening and frame checked before starting",
            "Installed level and square",
            "Opens and closes smoothly",
            "Locks, hinges and handles fitted",
            "QR sticker on the frame of every door",
            "Site cleaned, waste removed",
            "Use and warranty explained to the customer",
        ],
        CustomerSignature = "Customer signature",
        TechnicianSignature = "Technician signature",
        SignName = "Name",
        SignTime = "Date and time",
        Received = "I received the doors listed above in good condition.",
        Installed = "The doors listed above were installed and received in good condition.",
        ScanHint = "Scan to open the job in the technician app",
        NoDoors = "The order has no lines.",
        Route = "Route of the day",
        Stops = "Stops",
        Load = "Load",
        Capacity = "Capacity",
        OverBooked = "Above the team capacity",
        Reference = "Order / ticket",
        Check = "Done",
        Empty = "No jobs for this team on this day.",
        Page = "Page",
        Of = "of",
        Whatsapp = "WhatsApp",
        NotSet = "—",
    };

    private JobCardText(bool arabic) => Arabic = arabic;

    public bool Arabic { get; }

    public required string DeliveryTitle { get; init; }

    public required string InstallationTitle { get; init; }

    public required string DaySheetTitle { get; init; }

    public required string Order { get; init; }

    public required string Date { get; init; }

    public required string Window { get; init; }

    public required string Am { get; init; }

    public required string Pm { get; init; }

    public required string Customer { get; init; }

    public required string Job { get; init; }

    public required string Phone { get; init; }

    public required string Address { get; init; }

    public required string Kind { get; init; }

    public required string Delivery { get; init; }

    public required string Installation { get; init; }

    public required string Service { get; init; }

    public required string Team { get; init; }

    public required string Members { get; init; }

    public required string Status { get; init; }

    public required string Planned { get; init; }

    public required string OnTheWay { get; init; }

    public required string Done { get; init; }

    public required string Failed { get; init; }

    public required string Doors { get; init; }

    public required string Model { get; init; }

    public required string Color { get; init; }

    public required string Size { get; init; }

    public required string Qty { get; init; }

    public required string Units { get; init; }

    public required string Total { get; init; }

    public required string Notes { get; init; }

    public required string OrderNotes { get; init; }

    public required string Checklist { get; init; }

    public required IReadOnlyList<string> DeliveryChecks { get; init; }

    public required IReadOnlyList<string> InstallationChecks { get; init; }

    public required string CustomerSignature { get; init; }

    public required string TechnicianSignature { get; init; }

    public required string SignName { get; init; }

    public required string SignTime { get; init; }

    public required string Received { get; init; }

    public required string Installed { get; init; }

    public required string ScanHint { get; init; }

    public required string NoDoors { get; init; }

    public required string Route { get; init; }

    public required string Stops { get; init; }

    public required string Load { get; init; }

    public required string Capacity { get; init; }

    public required string OverBooked { get; init; }

    public required string Reference { get; init; }

    public required string Check { get; init; }

    public required string Empty { get; init; }

    public required string Page { get; init; }

    public required string Of { get; init; }

    public required string Whatsapp { get; init; }

    public required string NotSet { get; init; }

    public static JobCardText For(DocumentLanguage language) => language == DocumentLanguage.Ar ? ArabicText : EnglishText;

    public string Title(TeamKind kind) => kind == TeamKind.Delivery ? DeliveryTitle : InstallationTitle;

    public string KindName(TeamKind kind) => kind == TeamKind.Delivery ? Delivery : Installation;

    /// <summary>The kind of a day sheet row: <c>delivery</c>, <c>installation</c> or <c>service</c>.</summary>
    public string KindName(string kind) => kind switch
    {
        "delivery" => Delivery,
        "installation" => Installation,
        _ => Service,
    };

    public string WindowName(JobWindow window) => window == JobWindow.Am ? Am : Pm;

    public string StatusName(JobStatus status) => status switch
    {
        JobStatus.OnTheWay => OnTheWay,
        JobStatus.Done => Done,
        JobStatus.Failed => Failed,
        _ => Planned,
    };

    public IReadOnlyList<string> Checks(TeamKind kind) => kind == TeamKind.Delivery ? DeliveryChecks : InstallationChecks;

    public string Acknowledgement(TeamKind kind) => kind == TeamKind.Delivery ? Received : Installed;

    public string CompanyName(CompanyInfo company) => Arabic ? company.NameAr : company.NameEn;

    public string CompanyAddress(CompanyInfo company) => Arabic ? company.AddressAr : company.AddressEn;
}

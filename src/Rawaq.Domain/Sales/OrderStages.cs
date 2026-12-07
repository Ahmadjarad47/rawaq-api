namespace Rawaq.Domain.Sales;

/// <summary>The six stages of an order (the front end <c>STAGES</c>): the index is stored, the key is what the API and the CSV show.</summary>
public static class OrderStages
{
    public const int Measure = 0;
    public const int Production = 1;
    public const int Quality = 2;
    public const int Ready = 3;
    public const int Delivered = 4;
    public const int Installed = 5;
    public const int Count = 6;

    private static readonly string[] Keys = ["measure", "production", "quality", "ready", "delivered", "installed"];

    private static readonly (string Ar, string En)[] Names =
    [
        ("القياس والتصميم", "Measure & design"),
        ("الإنتاج", "Production"),
        ("فحص الجودة", "Quality check"),
        ("جاهز للتسليم", "Ready"),
        ("تم التسليم", "Delivered"),
        ("تم التركيب", "Installed"),
    ];

    public static bool IsValid(int stage) => stage is >= 0 and < Count;

    public static string Key(int stage) => IsValid(stage) ? Keys[stage] : string.Empty;

    public static (string Ar, string En) Name(int stage) => Names[Math.Clamp(stage, 0, Count - 1)];
}

using System.Text.Json.Serialization;

namespace Rawaq.Domain.Inventory;

/// <summary>A voucher line the stock cannot cover (R12): what the voucher needs, what the item has and the difference (<c>short</c> in JSON).</summary>
public sealed record VoucherShortage(Guid ItemId, string ItemName, decimal Need, decimal Have, [property: JsonPropertyName("short")] decimal Missing);

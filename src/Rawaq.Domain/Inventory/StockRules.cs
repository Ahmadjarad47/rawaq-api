using System.Text.Json;

namespace Rawaq.Domain.Inventory;

/// <summary>The stock rules the aggregate, the lists and the reorder suggestions share (the front end <c>stock-rules.ts</c>).</summary>
public static class StockRules
{
    public const string Ok = "ok";
    public const string Low = "low";
    public const string Out = "out";

    /// <summary><c>out</c> at zero, <c>low</c> at or below the minimum, otherwise <c>ok</c> (the front end <c>stockLevel</c>).</summary>
    public static string Level(decimal qty, decimal minQty) => qty <= 0 ? Out : qty <= minQty ? Low : Ok;

    /// <summary>R18: the quantity that brings an item back to twice its minimum, never negative.</summary>
    public static decimal ReorderQty(decimal qty, decimal minQty) => Math.Max(2 * minQty - qty, 0m);

    public static string Text(StockMoveKind kind) => JsonNamingPolicy.KebabCaseLower.ConvertName(kind.ToString());
}

using System.Globalization;

namespace Rawaq.Domain.Catalog.Media;

/// <summary>The storage keys (spec 28 section 2.2): <c>catalog/{productId:N}/{mediaId:N}/{variant}</c>. Only the server makes them.</summary>
public static class ProductMediaKeys
{
    /// <summary>Every product media key starts with this (the sweep of R16 lists it).</summary>
    public const string Root = "catalog/";

    /// <summary>The folder of one media row, without the trailing slash.</summary>
    public static string Prefix(Guid productId, Guid mediaId) =>
        string.Create(CultureInfo.InvariantCulture, $"{Root}{productId:N}/{mediaId:N}");

    public static string For(Guid productId, Guid mediaId, MediaVariant variant) =>
        $"{Prefix(productId, mediaId)}/{MediaVariants.FileName(variant)}";
}

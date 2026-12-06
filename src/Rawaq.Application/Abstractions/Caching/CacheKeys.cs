using System.Globalization;
using System.IO.Hashing;
using System.Text;

namespace Rawaq.Application.Abstractions.Caching;

/// <summary>Builds <c>{area}:{query}:{hash(params)}</c> keys. The global prefix <c>rawaq:v1:</c> is added by the cache itself.</summary>
public static class CacheKeys
{
    public static string For(string area, string query, params (string Name, object? Value)[] parameters)
    {
        var text = string.Join('&', parameters.OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}={Convert.ToString(p.Value, CultureInfo.InvariantCulture)}"));
        var hash = XxHash64.HashToUInt64(Encoding.UTF8.GetBytes(text));
        return $"{area}:{query}:{hash:x16}";
    }
}

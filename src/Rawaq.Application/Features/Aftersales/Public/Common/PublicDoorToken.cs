using System.Text.RegularExpressions;

namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>The shape of a public door token: 32 lower-case hex characters. Anything else is unknown without a query.</summary>
internal static partial class PublicDoorToken
{
    public static bool IsWellFormed(string? token) => token is { Length: 32 } && Shape().IsMatch(token);

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex Shape();
}

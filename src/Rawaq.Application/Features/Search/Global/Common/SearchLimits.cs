namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>The limits of the request (spec 14 R1, R2).</summary>
internal static class SearchLimits
{
    public const int MinLength = 2;

    public const int MaxLength = 100;

    public const int DefaultLimit = 5;

    public const int MaxLimit = 10;
}

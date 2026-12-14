namespace Rawaq.Application.Abstractions.Search;

/// <summary>The rank of a hit inside its group (spec 14 R7): the SQL of a source returns 0, 1 or 2 and the hit carries the name.</summary>
public static class SearchMatch
{
    public const string Exact = "exact";

    public const string Prefix = "prefix";

    public const string Contains = "contains";

    public static string Of(int rank) => rank switch
    {
        0 => Exact,
        1 => Prefix,
        _ => Contains,
    };
}

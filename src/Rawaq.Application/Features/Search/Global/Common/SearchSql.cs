namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>
/// Collects the parameters of a search statement: <see cref="Add"/> returns the positional placeholder (<c>{0}</c>, <c>{1}</c>…) that <c>IRawSql</c>
/// turns into a real command parameter, so no value is ever written into the SQL text.
/// </summary>
internal sealed class SearchSql
{
    private readonly List<object?> _args = [];

    public object?[] Args => [.. _args];

    public string Add(object? value)
    {
        _args.Add(value);
        return "{" + (_args.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
    }
}

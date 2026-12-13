using Rawaq.Application.Common.Search;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Abstractions.Search;

/// <summary>
/// The text of a search ready for SQL (spec 14 R5-R7). Every pattern is escaped (<c>%</c>, <c>_</c> and <c>\</c> are literal; <c>\</c> is also the default
/// <c>LIKE</c> escape of PostgreSQL). <see cref="Lower"/> is for numbers and codes, <see cref="Normalized"/> for names (<see cref="ArabicSearch"/>).
/// The phone fields are set only when the text is a phone (R6). A text shorter than <see cref="ContainsFrom"/> characters has no trigram, so
/// <see cref="Text"/> and <see cref="Name"/> match the start only (R5): "contains" two letters is every row of a big table.
/// </summary>
public sealed record SearchTerms(string Query, string Lower, string Normalized, string? PhoneDigits, IReadOnlyList<string> PhoneCandidates, DateOnly Today)
{
    /// <summary>The length from which the text is looked for anywhere (a trigram needs three characters).</summary>
    public const int ContainsFrom = 3;

    /// <summary>R6: digits and these separators only.</summary>
    private const string PhoneSeparators = " +-().";

    private bool Short => Normalized.Length < ContainsFrom;

    /// <summary><c>%lower%</c> (or <c>lower%</c> when short): the number or code contains the text.</summary>
    public string Text => Short ? Prefix : SearchPattern.Contains(Lower);

    /// <summary><c>lower%</c>: the number or code starts with the text.</summary>
    public string Prefix => SearchPattern.StartsWith(Lower);

    /// <summary><c>%normalised%</c> (or <c>normalised%</c> when short): the normalised name contains the text.</summary>
    public string Name => Short ? NamePrefix : SearchPattern.Contains(Normalized);

    /// <summary><c>normalised%</c>: the normalised name starts with the text.</summary>
    public string NamePrefix => SearchPattern.StartsWith(Normalized);

    /// <summary><c>%digits%</c> with the shortest candidate (no 00 or 965 in front), or null when the text is not a phone.</summary>
    public string? PhoneContains => PhoneDigits is null ? null : "%" + PhoneDigits + "%";

    public bool IsPhone => PhoneDigits is not null;

    public static SearchTerms Create(string query, DateOnly today)
    {
        var trimmed = query.Trim();
        var digits = PhoneKey.Digits(trimmed);
        var isPhone = digits.Length >= SearchPattern.MinPhoneDigits && trimmed.All(c => char.IsAsciiDigit(c) || PhoneSeparators.Contains(c, StringComparison.Ordinal));
        var candidates = isPhone ? PhoneKey.Candidates(trimmed) : [];
        var shortest = isPhone ? candidates.OrderBy(c => c.Length).First() : null;
        return new SearchTerms(trimmed, trimmed.ToLowerInvariant(), ArabicSearch.Normalize(trimmed), shortest, candidates, today);
    }
}

namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>What every search statement selects (aliases <c>id, title, title_en, subtitle, status, rank</c>).</summary>
internal sealed class SearchRow
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? TitleEn { get; set; }

    public string? Subtitle { get; set; }

    public string? Status { get; set; }

    /// <summary>0 exact, 1 prefix, 2 contains (spec 14 R7).</summary>
    public int Rank { get; set; }
}

namespace Rawaq.Application.Common.Export;

/// <summary>A status cell: <paramref name="Key"/> is what the CSV keeps (the API key), <paramref name="Label"/> what the Excel shows, in the color of <paramref name="Tone"/>.</summary>
public sealed record ExportStatus(string Key, string Label, ExportTone Tone);

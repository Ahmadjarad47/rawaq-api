namespace Rawaq.Application.Common.Export;

/// <summary>A number with a status color (part 23: a margin that is orange when low and red when negative). The CSV keeps the plain number; the Excel keeps a real number in the color of <paramref name="Tone"/>.</summary>
public sealed record ExportToned(decimal Value, ExportTone Tone);

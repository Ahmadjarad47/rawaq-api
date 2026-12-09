namespace Rawaq.Application.Common.Export;

/// <summary>A generated export download (CSV or Excel).</summary>
public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

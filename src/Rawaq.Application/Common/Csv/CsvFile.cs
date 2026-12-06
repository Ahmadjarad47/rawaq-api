namespace Rawaq.Application.Common.Csv;

/// <summary>A generated CSV download: UTF-8 with a byte order mark so Excel reads Arabic correctly.</summary>
public sealed record CsvFile(string FileName, byte[] Content);

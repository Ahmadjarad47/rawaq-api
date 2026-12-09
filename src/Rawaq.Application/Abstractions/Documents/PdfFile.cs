namespace Rawaq.Application.Abstractions.Documents;

/// <summary>A rendered PDF with the file name the download carries.</summary>
public sealed record PdfFile(string FileName, byte[] Content);

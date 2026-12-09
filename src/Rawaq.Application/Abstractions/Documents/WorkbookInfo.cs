namespace Rawaq.Application.Abstractions.Documents;

/// <summary>What the title rows and the file properties of an Excel export say: the company, who exported it and when (an instant, shown in Kuwait time).</summary>
public sealed record WorkbookInfo(string CompanyName, string UserName, DateTimeOffset ExportedAt);

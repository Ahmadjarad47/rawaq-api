using Rawaq.Application.Common.Export;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Writes the designed Excel file of an export table (spec 13 section 6.3). Implemented in Infrastructure (ClosedXML).</summary>
public interface IWorkbookWriter
{
    byte[] Write(ExportTable table, WorkbookInfo info);
}

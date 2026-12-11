namespace Rawaq.Application.Abstractions.Documents;

/// <summary>A line of the summary under the survey table: a product (in the document language) and the doors of it (the sum of the quantities). A null name is the openings with no product yet.</summary>
public sealed record SurveyProductTotal(string? Product, int Qty);

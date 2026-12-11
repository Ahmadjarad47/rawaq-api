namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>A quote made by the conversion: its number, total and how many lines it has.</summary>
public sealed record ConvertedQuote(Guid Id, string No, decimal Total, int Lines);

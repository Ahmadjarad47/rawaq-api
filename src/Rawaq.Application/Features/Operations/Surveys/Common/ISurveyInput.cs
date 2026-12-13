namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>The body of a survey create and replace (spec 21 section 5), shared by both commands so one resolver reads either. A missing name, phone or city is filled from the customer or the quote (R2).</summary>
public interface ISurveyInput
{
    Guid? ClientId { get; }

    Guid? CustomerId { get; }

    Guid? QuoteId { get; }

    string? ContactName { get; }

    string? Phone { get; }

    string? Address { get; }

    string? City { get; }

    DateOnly? VisitDate { get; }

    Guid? TeamId { get; }

    string? Surveyor { get; }

    string? Notes { get; }

    IReadOnlyList<SurveyOpeningInput>? Openings { get; }
}

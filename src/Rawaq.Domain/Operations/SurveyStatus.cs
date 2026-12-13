namespace Rawaq.Domain.Operations;

/// <summary>The status of a site survey (spec 21 R8 to R17). The API and the database write it kebab-case.</summary>
public enum SurveyStatus
{
    Draft,
    Submitted,
    Converted,
    Cancelled,
}

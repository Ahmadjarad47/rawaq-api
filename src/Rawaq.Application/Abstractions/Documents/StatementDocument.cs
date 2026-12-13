using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Everything the account statement PDF and Excel print (spec 20 section 6); the renderers decide nothing, they only lay this out.</summary>
public sealed record StatementDocument(
    DocumentLanguage Language,
    DateOnly IssueDate,
    StatementCustomer Customer,
    string CustomerTypeName,
    StatementProject? Project,
    DateOnly From,
    DateOnly To,
    decimal Opening,
    IReadOnlyList<StatementLine> Lines,
    IReadOnlyList<StatementPendingOrder> Uninvoiced,
    StatementSummary Summary,
    CompanyInfo Company,
    ContactInfo Contact);

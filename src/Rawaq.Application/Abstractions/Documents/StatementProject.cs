using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>The project a statement is limited to.</summary>
public sealed record StatementProject(Guid Id, string No, string Name, string Site, ProjectStatus Status, decimal RetentionPercent);

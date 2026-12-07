namespace Rawaq.Domain.Operations;

/// <summary>What a job needs when it is created or edited. The kind is the team kind (R14); the address is the order site when the client sends none (the handler fills it in).</summary>
public sealed record JobDraft(Guid OrderId, Guid TeamId, TeamKind Kind, DateOnly Date, JobWindow Window, string? Address, string? Notes);

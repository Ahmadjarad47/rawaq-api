namespace Rawaq.Domain.Crm;

/// <summary>What a client sends for a contact book entry (create or update).</summary>
public sealed record ContactDraft(string Name, string Phone, string? Role, string? Company, string? Notes);

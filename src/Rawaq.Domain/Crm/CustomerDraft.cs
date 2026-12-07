namespace Rawaq.Domain.Crm;

/// <summary>What a client sends for a customer (create or update). <c>Type</c> is a <c>customer-type</c> lookup code.</summary>
public sealed record CustomerDraft(
    string Name,
    string Type,
    string Phone,
    string? Email,
    string? City,
    CustomerStatus Status,
    string? Notes);

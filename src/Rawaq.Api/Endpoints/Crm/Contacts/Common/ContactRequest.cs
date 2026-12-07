namespace Rawaq.Api.Endpoints.Crm.Contacts.Common;

/// <summary>The body of create and update of a contact book entry.</summary>
public sealed record ContactRequest(string Name, string Phone, string? Role, string? Company, string? Notes);

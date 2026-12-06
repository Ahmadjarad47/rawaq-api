namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateContact;

/// <summary><c>whatsapp</c> is digits only (8 to 15).</summary>
public sealed record UpdateContactRequest(string? Phone, string? Whatsapp, string? Email);

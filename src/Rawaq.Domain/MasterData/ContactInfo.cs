namespace Rawaq.Domain.MasterData;

/// <summary>The contact details the public site shows. <c>Whatsapp</c> is digits only (international format, no plus).</summary>
public sealed record ContactInfo(string Phone, string Whatsapp, string Email);

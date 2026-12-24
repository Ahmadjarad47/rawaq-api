namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>What an e-mail shows of the company: its name, contact details and site (from the settings).</summary>
public sealed record EmailBrand(string NameAr, string NameEn, string Phone, string Whatsapp, string Email, string SiteUrl);

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>Who to meet on site: the name, the phone and a WhatsApp link (null when the phone cannot make one).</summary>
public sealed record TechCustomer(string Name, string? Phone, string? WhatsappUrl);

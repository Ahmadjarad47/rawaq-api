namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Who a customer message goes to: a name, a phone (any format) and/or an e-mail, and the customer record when there is one.</summary>
public sealed record MessageRecipient(string Name, string? Phone, string? Email = null, Guid? CustomerId = null);

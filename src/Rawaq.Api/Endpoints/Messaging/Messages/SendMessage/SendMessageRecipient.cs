namespace Rawaq.Api.Endpoints.Messaging.Messages.SendMessage;

/// <summary>A recipient that is not a customer record.</summary>
public sealed record SendMessageRecipient(string? Name, string? Phone, string? Email);

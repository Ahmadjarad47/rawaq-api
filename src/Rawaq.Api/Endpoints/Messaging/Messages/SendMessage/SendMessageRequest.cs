namespace Rawaq.Api.Endpoints.Messaging.Messages.SendMessage;

/// <summary>
/// <c>templateCode</c>, the recipient (<c>customerId</c> or <c>to</c> with a name and a phone or e-mail), <c>lang</c> (<c>ar</c>|<c>en</c>, default from the settings), <c>vars</c> (the template variables),
/// <c>channel</c> (only <c>email</c> may be asked) and the optional subject (<c>subjectType</c>: quote, order, service_ticket, customer).
/// </summary>
public sealed record SendMessageRequest(
    string TemplateCode, Guid? CustomerId, SendMessageRecipient? To, string? Lang, Dictionary<string, string>? Vars, string? Channel, string? SubjectType, Guid? SubjectId, string? EmailSubject = null);

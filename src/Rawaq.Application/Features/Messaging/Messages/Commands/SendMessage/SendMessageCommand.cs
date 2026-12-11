using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.SendMessage;

/// <summary>
/// The general «send a message to a customer» (customers.edit): a template, the recipient (a customer, or a name with a phone or e-mail), the variables and the language
/// (null: the settings language). <c>Channel</c> may only ask for <c>email</c>. R7 to R12.
/// </summary>
public sealed record SendMessageCommand(
    string TemplateCode, Guid? CustomerId, string? ToName, string? ToPhone, string? ToEmail, string? Lang, IReadOnlyDictionary<string, string>? Vars, string? Channel, string? SubjectType, Guid? SubjectId)
    : ICommand<SendMessageResponse>, ITransactionalCommand;

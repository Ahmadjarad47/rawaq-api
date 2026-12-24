using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.SendMessage;

internal sealed class SendMessageCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, TemplateStore templates, ICustomerMessenger messenger) : ICommandHandler<SendMessageCommand, SendMessageResponse>
{
    public async ValueTask<Result<SendMessageResponse>> Handle(SendMessageCommand command, CancellationToken cancellationToken)
    {
        if (await templates.FindAsync(command.TemplateCode, cancellationToken) is null)
        {
            return MessageErrors.TemplateNotFound;
        }

        MessageRecipient recipient;
        if (command.CustomerId is { } customerId)
        {
            var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken);
            if (customer is null)
            {
                return MessageErrors.CustomerNotFound;
            }

            recipient = new MessageRecipient(customer.Name, command.ToPhone ?? customer.Phone, command.ToEmail ?? customer.Email, customer.Id);
        }
        else if (!string.IsNullOrWhiteSpace(command.ToName))
        {
            recipient = new MessageRecipient(command.ToName, command.ToPhone, command.ToEmail);
        }
        else
        {
            return MessageErrors.RecipientRequired;
        }

        var byEmail = command.Channel == "email";
        var result = await messenger.QueueAsync(
            new CustomerMessageDraft(command.TemplateCode, recipient, command.Vars ?? new Dictionary<string, string>(), command.Lang, command.SubjectType, command.SubjectId, PreferEmail: byEmail, EmailOnly: byEmail,
                EmailSubject: command.EmailSubject),
            cancellationToken);
        switch (result.Outcome)
        {
            case QueueOutcome.TemplateInactive:
                return MessageErrors.TemplateInactive;
            case QueueOutcome.TooLong:
                return MessageErrors.TooLong;
            case QueueOutcome.NoRecipient:
                return byEmail ? MessageErrors.EmailUnavailable : MessageErrors.InvalidPhone;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var message = await db.OutboundMessages.AsNoTracking().FirstAsync(m => m.Id == result.MessageId, cancellationToken);
        return new SendMessageResponse(message.Id, message.Channel, message.Status, result.WaLink, message.Body, message.Version);
    }
}

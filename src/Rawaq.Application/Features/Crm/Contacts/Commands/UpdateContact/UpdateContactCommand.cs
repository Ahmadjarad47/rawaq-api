using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.UpdateContact;

/// <summary>R6, R11: edits a contact book entry (If-Match).</summary>
public sealed record UpdateContactCommand(Guid Id, string Name, string Phone, string? Role, string? Company, string? Notes, uint ExpectedVersion)
    : ICommand<ContactResponse>;

using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.DeleteContact;

/// <summary>R11: deletes a contact book entry for good (nothing points at it).</summary>
public sealed record DeleteContactCommand(Guid Id, uint ExpectedVersion) : ICommand;

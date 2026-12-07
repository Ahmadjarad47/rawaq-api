using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.CreateContact;

/// <summary>R6: adds a contact book entry.</summary>
public sealed record CreateContactCommand(string Name, string Phone, string? Role, string? Company, string? Notes) : ICommand<ContactResponse>;

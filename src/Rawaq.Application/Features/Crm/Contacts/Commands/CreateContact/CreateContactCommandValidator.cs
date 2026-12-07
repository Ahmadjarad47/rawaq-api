using FluentValidation;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.CreateContact;

internal sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    public CreateContactCommandValidator()
    {
        RuleFor(c => c.Name).ContactName();
        RuleFor(c => c.Phone).ContactPhone();
        RuleFor(c => c.Role).ContactRole();
        RuleFor(c => c.Company).ContactCompany();
        RuleFor(c => c.Notes).ContactNotes();
    }
}

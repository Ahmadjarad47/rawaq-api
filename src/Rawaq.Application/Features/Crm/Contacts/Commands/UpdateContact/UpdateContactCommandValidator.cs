using FluentValidation;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Commands.UpdateContact;

internal sealed class UpdateContactCommandValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactCommandValidator()
    {
        RuleFor(c => c.Name).ContactName();
        RuleFor(c => c.Phone).ContactPhone();
        RuleFor(c => c.Role).ContactRole();
        RuleFor(c => c.Company).ContactCompany();
        RuleFor(c => c.Notes).ContactNotes();
    }
}

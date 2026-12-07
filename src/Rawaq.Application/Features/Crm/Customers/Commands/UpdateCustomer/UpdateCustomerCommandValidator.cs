using FluentValidation;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(c => c.Name).CustomerName();
        RuleFor(c => c.Phone).CustomerPhone();
        RuleFor(c => c.Email).CustomerEmail();
        RuleFor(c => c.Type).CustomerType();
        RuleFor(c => c.City).CustomerCity();
        RuleFor(c => c.Notes).CustomerNotes();
    }
}

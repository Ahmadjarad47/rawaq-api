using FluentValidation;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(c => c.Name).CustomerName();
        RuleFor(c => c.Phone).CustomerPhone();
        RuleFor(c => c.Email).CustomerEmail();
        RuleFor(c => c.Type).CustomerType();
        RuleFor(c => c.City).CustomerCity();
        RuleFor(c => c.Notes).CustomerNotes();
    }
}

using FluentValidation;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.UpdateUser;

internal sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(c => c.Name).PersonName();
        RuleFor(c => c.NameEn).OptionalName();
        RuleFor(c => c.Email).EmailAddress();
        RuleFor(c => c.Phone).Phone();
        RuleFor(c => c.Department).Department();
        RuleFor(c => c.JobTitle).JobTitle();
        RuleFor(c => c.Notes).Notes();
        RuleFor(c => c.AvatarColor).AvatarColor();
        RuleFor(c => c.RoleId).NotEmpty().WithMessage("الدور مطلوب.");
    }
}

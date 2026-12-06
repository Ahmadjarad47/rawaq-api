using FluentValidation;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetUsers;

internal sealed class GetUsersQueryValidator : AbstractValidator<GetUsersQuery>
{
    public GetUsersQueryValidator() =>
        RuleFor(q => q.Filter.Sort).Must(UserFilter.IsValidSort)
            .WithMessage("الترتيب يجب أن يكون واحداً من: name, role, status, lastLogin, createdAt (مع - للتنازلي).");
}

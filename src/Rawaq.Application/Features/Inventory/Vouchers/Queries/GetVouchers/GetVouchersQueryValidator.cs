using FluentValidation;

namespace Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVouchers;

internal sealed class GetVouchersQueryValidator : AbstractValidator<GetVouchersQuery>
{
    public GetVouchersQueryValidator()
    {
        RuleFor(q => q.Status)
            .Must(v => string.IsNullOrEmpty(v) || GetVouchersQuery.Statuses.Contains(v)).WithMessage("الحالة: draft أو issued أو cancelled.");
        RuleFor(q => q)
            .Must(q => q.From is null || q.To is null || q.From <= q.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.")
            .OverridePropertyName("from");
    }
}

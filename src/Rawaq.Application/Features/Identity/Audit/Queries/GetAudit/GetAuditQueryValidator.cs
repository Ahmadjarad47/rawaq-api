using FluentValidation;
using Rawaq.Application.Features.Identity.Audit.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.GetAudit;

internal sealed class GetAuditQueryValidator : AbstractValidator<GetAuditQuery>
{
    public GetAuditQueryValidator()
    {
        RuleFor(q => q.Filter.Category).Must(AuditFilter.IsValidCategory).WithMessage("الفئة يجب أن تكون security أو data.");
        RuleFor(q => q.Filter).Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}

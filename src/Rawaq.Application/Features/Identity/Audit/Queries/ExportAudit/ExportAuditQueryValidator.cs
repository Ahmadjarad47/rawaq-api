using FluentValidation;
using Rawaq.Application.Features.Identity.Audit.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.ExportAudit;

internal sealed class ExportAuditQueryValidator : AbstractValidator<ExportAuditQuery>
{
    public ExportAuditQueryValidator()
    {
        RuleFor(q => q.Filter.From).NotNull().WithMessage("تاريخ البداية (from) مطلوب للتصدير.");
        RuleFor(q => q.Filter.To).NotNull().WithMessage("تاريخ النهاية (to) مطلوب للتصدير.");
        RuleFor(q => q.Filter.Category).Must(AuditFilter.IsValidCategory).WithMessage("الفئة يجب أن تكون security أو data.");
        RuleFor(q => q.Filter).Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}

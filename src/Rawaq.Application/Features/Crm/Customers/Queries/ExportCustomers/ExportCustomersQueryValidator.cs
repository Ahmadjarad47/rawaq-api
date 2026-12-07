using FluentValidation;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.ExportCustomers;

internal sealed class ExportCustomersQueryValidator : AbstractValidator<ExportCustomersQuery>
{
    public ExportCustomersQueryValidator()
    {
        RuleFor(q => q.Filter.Sort)
            .Must(sort => string.IsNullOrEmpty(sort) || CustomerFilter.SortFields.Contains(sort.TrimStart('-')))
            .WithMessage("الفرز بأحد الحقول: name أو created أو orders أو total أو outstanding (و - قبله للتنازلي).");
        RuleFor(q => q.Filter.Status)
            .Must(status => string.IsNullOrEmpty(status) || CustomerFilter.Statuses.Contains(status))
            .WithMessage("الحالة: active أو inactive أو all.");
    }
}

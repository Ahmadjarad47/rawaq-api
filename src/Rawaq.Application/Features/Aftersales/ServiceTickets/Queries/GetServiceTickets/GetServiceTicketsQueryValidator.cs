using FluentValidation;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTickets;

internal sealed class GetServiceTicketsQueryValidator : AbstractValidator<GetServiceTicketsQuery>
{
    public GetServiceTicketsQueryValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || ServiceTicketFilter.Statuses.Contains(v)).WithMessage("الحالة: open أو scheduled أو done أو closed أو cancelled أو all.");
        RuleFor(q => q.Filter)
            .Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}

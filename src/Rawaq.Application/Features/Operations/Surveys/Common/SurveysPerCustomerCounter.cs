using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>Source <c>surveys</c> for a customer delete (spec 21): every survey of the customer counts (index <c>ix_surveys_customer</c>).</summary>
internal sealed class SurveysPerCustomerCounter(IApplicationDbContext db) : IUsageCounter<Customer>
{
    public string Source => "surveys";

    public Task<int> CountAsync(Customer target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Surveys.CountAsync(s => s.CustomerId == id, cancellationToken);
    }
}

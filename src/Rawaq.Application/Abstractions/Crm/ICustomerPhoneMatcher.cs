using Rawaq.Domain.Crm;

namespace Rawaq.Application.Abstractions.Crm;

/// <summary>
/// R7: finds the customer a phone belongs to (<c>phone_digits = ANY(PhoneKey.Candidates)</c>). The phone is not unique, so the active customer
/// wins over an inactive one, then the oldest. The returned customer is tracked, so the quote conversion (part 06) can reactivate it.
/// </summary>
public interface ICustomerPhoneMatcher
{
    Task<Customer?> FindAsync(string phone, CancellationToken cancellationToken);
}

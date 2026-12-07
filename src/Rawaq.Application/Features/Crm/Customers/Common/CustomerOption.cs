using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>A customer in the picker of the order form.</summary>
public sealed record CustomerOption(Guid Id, string Name, string Phone, CustomerStatus Status);

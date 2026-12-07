using Rawaq.Domain.Crm;

namespace Rawaq.Api.Endpoints.Crm.Customers.Common;

/// <summary>The body of create and update. <c>type</c> is a customer-type lookup code; <c>status</c> is active or inactive (missing: active on create, unchanged on update).</summary>
public sealed record CustomerRequest(string Name, string Type, string Phone, string? Email, string? City, CustomerStatus? Status, string? Notes);

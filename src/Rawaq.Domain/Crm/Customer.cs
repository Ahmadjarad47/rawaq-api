using Rawaq.Domain.Common;

namespace Rawaq.Domain.Crm;

/// <summary>
/// A customer (<c>crm.customers</c>). The type is a <c>customer-type</c> lookup code. The phone is not unique (companies share a switchboard);
/// matching goes through <see cref="PhoneKey"/>. The rules that need the database (type exists and is active, protected delete) live in the handlers.
/// </summary>
public sealed class Customer : AuditableEntity
{
    public const int NameMaxLength = 150;
    public const int CityMaxLength = 80;

    private Customer()
    {
    }

    private Customer(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public string? City { get; private set; }

    public CustomerStatus Status { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>R1, R2 and the lengths. The type is only checked for being present (the handler checks it against the lookups, R3).</summary>
    public static Result Validate(CustomerDraft d)
    {
        if (d.Name?.Trim().Length is not (> 0 and <= NameMaxLength))
        {
            return CustomerErrors.NameInvalid;
        }

        if (!CrmRules.IsPhone(d.Phone))
        {
            return CustomerErrors.PhoneInvalid;
        }

        if (!string.IsNullOrWhiteSpace(d.Email) && !CrmRules.IsEmail(d.Email))
        {
            return CustomerErrors.EmailInvalid;
        }

        if ((d.City?.Trim().Length ?? 0) > CityMaxLength)
        {
            return CustomerErrors.CityInvalid;
        }

        if ((d.Notes?.Trim().Length ?? 0) > CrmRules.NotesMaxLength)
        {
            return CustomerErrors.NotesInvalid;
        }

        return string.IsNullOrWhiteSpace(d.Type) ? CustomerErrors.TypeUnknown : Result.Success();
    }

    /// <summary>Builds the customer. <paramref name="id"/> is for the development seed (fixed ids); otherwise the id is generated.</summary>
    public static Result<Customer> Create(CustomerDraft draft, Guid? id = null)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var customer = id is { } fixedId ? new Customer(fixedId) : new Customer();
        customer.Assign(draft);
        return customer;
    }

    public Result Update(CustomerDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        Assign(draft);
        return Result.Success();
    }

    /// <summary>A customer who buys again comes back as active (spec 05, convert).</summary>
    public void Reactivate() => Status = CustomerStatus.Active;

    /// <summary>Keeps the e-mail a returning customer wrote on a new request when the record has none; an existing one is never replaced.</summary>
    public void FillEmail(string? email)
    {
        if (Email is null && CrmRules.Clean(email) is { } given && CrmRules.IsEmail(given))
        {
            Email = given;
        }
    }

    private void Assign(CustomerDraft d)
    {
        Name = d.Name.Trim();
        Type = d.Type.Trim();
        Phone = d.Phone.Trim();
        Email = CrmRules.Clean(d.Email);
        City = CrmRules.Clean(d.City);
        Status = d.Status;
        Notes = CrmRules.Clean(d.Notes);
    }
}

using Rawaq.Domain.Common;

namespace Rawaq.Domain.Crm;

/// <summary>An entry of the contact book (<c>crm.contacts</c>). The company is free text, not a link to a customer.</summary>
public sealed class Contact : AuditableEntity
{
    public const int NameMaxLength = 120;
    public const int RoleMaxLength = 80;
    public const int CompanyMaxLength = 120;

    private Contact()
    {
    }

    private Contact(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string? Role { get; private set; }

    public string? Company { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>R6.</summary>
    public static Result Validate(ContactDraft d)
    {
        if (d.Name?.Trim().Length is not (> 0 and <= NameMaxLength))
        {
            return ContactErrors.NameInvalid;
        }

        if (!CrmRules.IsPhone(d.Phone))
        {
            return ContactErrors.PhoneInvalid;
        }

        return (d.Role?.Trim().Length ?? 0) > RoleMaxLength
            || (d.Company?.Trim().Length ?? 0) > CompanyMaxLength
            || (d.Notes?.Trim().Length ?? 0) > CrmRules.NotesMaxLength
                ? ContactErrors.FieldsInvalid
                : Result.Success();
    }

    public static Result<Contact> Create(ContactDraft draft, Guid? id = null)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var contact = id is { } fixedId ? new Contact(fixedId) : new Contact();
        contact.Assign(draft);
        return contact;
    }

    public Result Update(ContactDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        Assign(draft);
        return Result.Success();
    }

    private void Assign(ContactDraft d)
    {
        Name = d.Name.Trim();
        Phone = d.Phone.Trim();
        Role = CrmRules.Clean(d.Role);
        Company = CrmRules.Clean(d.Company);
        Notes = CrmRules.Clean(d.Notes);
    }
}

using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.Sales;

/// <summary>
/// The terms of a contractor customer (<c>sales.contractor_terms</c>, one row per customer, keyed by the customer id): a general discount on the catalogue price, the
/// retention a new project starts with and the payment days shown on the statement. The fixed prices are rows of <see cref="ContractorPrice"/>; a change to them
/// touches this root so the version, the audit and the events follow it (spec 20 R19).
/// </summary>
public sealed class ContractorTerms : Entity, IAuditable
{
    public const decimal MaxDiscountPercent = 50m;
    public const int MaxPaymentDays = 180;
    public const int NotesMaxLength = 300;

    private ContractorTerms()
    {
    }

    private ContractorTerms(Guid customerId)
        : base(customerId)
    {
    }

    /// <summary>The customer these terms belong to (the same value as <see cref="Entity.Id"/>).</summary>
    public Guid CustomerId => Id;

    public decimal DiscountPercent { get; private set; }

    public decimal DefaultRetentionPercent { get; private set; }

    public int PaymentTermsDays { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public void SetCreated(DateTimeOffset at, Guid? by) => (CreatedAt, CreatedBy) = (at, by);

    public void SetUpdated(DateTimeOffset at, Guid? by) => (UpdatedAt, UpdatedBy) = (at, by);

    /// <summary>R19: the names of the rules the draft breaks: <c>discount</c>, <c>retention</c>, <c>days</c>, <c>notes</c>.</summary>
    public static IReadOnlyList<string> FailedRules(ContractorTermsDraft d)
    {
        var failed = new List<string>();
        if (d.DiscountPercent is < 0 or > MaxDiscountPercent || decimal.Round(d.DiscountPercent, 2) != d.DiscountPercent)
        {
            failed.Add("discount");
        }

        if (d.DefaultRetentionPercent is < 0 or > ContractProject.MaxRetentionPercent || decimal.Round(d.DefaultRetentionPercent, 2) != d.DefaultRetentionPercent)
        {
            failed.Add("retention");
        }

        if (d.PaymentTermsDays is < 0 or > MaxPaymentDays)
        {
            failed.Add("days");
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            failed.Add("notes");
        }

        return failed;
    }

    public static Result<ContractorTerms> Create(Guid customerId, ContractorTermsDraft draft)
    {
        var terms = new ContractorTerms(customerId);
        var result = terms.Update(draft, default, null);
        return result.IsSuccess ? terms : result.Error;
    }

    public Result Update(ContractorTermsDraft draft, DateTimeOffset at, Guid? by)
    {
        if (FailedRules(draft) is { Count: > 0 } failed)
        {
            return ContractorErrors.TermsInvalid(failed);
        }

        (DiscountPercent, DefaultRetentionPercent, PaymentTermsDays, Notes) = (draft.DiscountPercent, draft.DefaultRetentionPercent, draft.PaymentTermsDays, CrmRules.Clean(draft.Notes));
        if (at != default)
        {
            SetUpdated(at, by);
        }

        return Result.Success();
    }

    /// <summary>Marks the root as changed although only the price rows moved.</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);
}

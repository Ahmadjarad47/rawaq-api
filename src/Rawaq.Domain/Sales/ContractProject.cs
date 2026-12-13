using System.Globalization;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.Sales;

/// <summary>
/// A contract project (<c>sales.contract_projects</c>, spec 20): a big job of a contractor, made of several orders (one per phase or floor). It keeps the
/// agreed retention terms and the handover and release facts; its money totals are added up from its orders and never stored (<see cref="ProjectTotals"/>).
/// The rules that need the database (the customer, the orders, the protected delete) are the handlers' work.
/// </summary>
public sealed class ContractProject : AuditableEntity
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 120;
    public const int SiteMinLength = 2;
    public const int SiteMaxLength = 200;
    public const int NotesMaxLength = 500;
    public const decimal MaxRetentionPercent = 20m;
    public const int MaxRetentionMonths = 36;
    public const int DefaultRetentionMonths = 12;

    private ContractProject()
    {
    }

    /// <summary>The human number <c>PRJ-YYYY-NNN</c> (R3 of the numbering, yearly).</summary>
    public string No { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Site { get; private set; } = string.Empty;

    public ProjectStatus Status { get; private set; }

    public decimal RetentionPercent { get; private set; }

    public int RetentionMonths { get; private set; }

    public DateOnly? ExpectedHandover { get; private set; }

    public DateOnly? HandedOverOn { get; private set; }

    public DateOnly? RetentionReleasedOn { get; private set; }

    public decimal? RetentionReleasedAmount { get; private set; }

    public string? Notes { get; private set; }

    /// <summary><c>PRJ-{year}-{n:D3}</c>.</summary>
    public static string FormatNo(int year, long number) =>
        "PRJ-" + year.ToString("0000", CultureInfo.InvariantCulture) + "-" + number.ToString("000", CultureInfo.InvariantCulture);

    /// <summary>R10: the retention held, <c>round3(percent / 100 x invoiced)</c>.</summary>
    public static decimal RetentionOf(decimal percent, decimal invoiced) => decimal.Round(percent / 100m * invoiced, 3, MidpointRounding.AwayFromZero);

    /// <summary>R1: the names of the rules the draft breaks (empty when it is fine): <c>customer</c> (none sent), <c>name</c>, <c>site</c>, <c>notes</c>, <c>retentionPercent</c>, <c>retentionMonths</c>.</summary>
    public static IReadOnlyList<string> FailedRules(ProjectDraft d)
    {
        var failed = new List<string>();
        if (d.CustomerId == Guid.Empty)
        {
            failed.Add("customer");
        }

        if (d.Name?.Trim().Length is not (>= NameMinLength and <= NameMaxLength))
        {
            failed.Add("name");
        }

        if (d.Site?.Trim().Length is not (>= SiteMinLength and <= SiteMaxLength))
        {
            failed.Add("site");
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            failed.Add("notes");
        }

        if (d.RetentionPercent is < 0 or > MaxRetentionPercent || decimal.Round(d.RetentionPercent, 2) != d.RetentionPercent)
        {
            failed.Add("retentionPercent");
        }

        if (d.RetentionMonths is < 0 or > MaxRetentionMonths)
        {
            failed.Add("retentionMonths");
        }

        return failed;
    }

    public static Result<ContractProject> Create(string no, ProjectDraft draft)
    {
        if (FailedRules(draft) is { Count: > 0 } failed)
        {
            return ProjectErrors.Invalid(failed);
        }

        var project = new ContractProject { No = no, Status = ProjectStatus.Active, CustomerId = draft.CustomerId };
        project.Assign(draft);
        return project;
    }

    /// <summary>
    /// R1, R7, R8: an edit. The customer may not change when the project has orders (<paramref name="hasOrders"/>), and the retention percent may not change once the retention was released.
    /// </summary>
    public Result Update(ProjectDraft draft, bool hasOrders, DateTimeOffset at, Guid? by)
    {
        if (FailedRules(draft) is { Count: > 0 } failed)
        {
            return ProjectErrors.Invalid(failed);
        }

        if (draft.CustomerId != CustomerId && hasOrders)
        {
            return ProjectErrors.HasOrders;
        }

        if (RetentionReleasedOn is not null && draft.RetentionPercent != RetentionPercent)
        {
            return ProjectErrors.RetentionReleased;
        }

        CustomerId = draft.CustomerId;
        Assign(draft);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>R5: a closed project takes no new order.</summary>
    public Result CanTakeOrders() => Status == ProjectStatus.Closed ? ProjectErrors.Closed : Result.Success();

    /// <summary>R9: from <c>active</c> only, on a date that is not after <paramref name="today"/> (Kuwait); fixes <see cref="HandedOverOn"/>.</summary>
    public Result Handover(DateOnly on, DateOnly today, DateTimeOffset at, Guid? by)
    {
        if (Status != ProjectStatus.Active)
        {
            return ProjectErrors.NotActive;
        }

        if (on > today)
        {
            return ProjectErrors.HandoverInFuture;
        }

        (Status, HandedOverOn) = (ProjectStatus.HandedOver, on);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>R11: <c>handed_over_on + retention_months</c>, null until the handover.</summary>
    public DateOnly? RetentionDueOn => HandedOverOn?.AddMonths(RetentionMonths);

    /// <summary>
    /// R12: releases the retention once, as it is now (<paramref name="held"/>). Needs the status <c>handed-over</c> and a date not after <paramref name="today"/>; before
    /// the due date only with <paramref name="early"/>.
    /// </summary>
    public Result ReleaseRetention(DateOnly on, bool early, decimal held, DateOnly today, DateTimeOffset at, Guid? by)
    {
        if (RetentionReleasedOn is not null)
        {
            return ProjectErrors.RetentionAlreadyReleased;
        }

        if (Status != ProjectStatus.HandedOver)
        {
            return ProjectErrors.NotHandedOver;
        }

        if (on > today)
        {
            return ProjectErrors.ReleaseInFuture;
        }

        if (!early && RetentionDueOn is { } dueOn && on < dueOn)
        {
            return ProjectErrors.RetentionNotDue(dueOn);
        }

        (RetentionReleasedOn, RetentionReleasedAmount) = (on, held);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>
    /// R13: closes a handed over project once its retention is released (or there is none to release), every order is completed or cancelled and nothing is due.
    /// <c>reasons</c> lists what still blocks it: <c>retention</c>, <c>orders</c>, <c>due</c>.
    /// </summary>
    public Result Close(ProjectTotals totals, DateTimeOffset at, Guid? by)
    {
        if (Status != ProjectStatus.HandedOver)
        {
            return ProjectErrors.NotHandedOverToClose;
        }

        var reasons = new List<string>();
        if (RetentionReleasedOn is null && RetentionPercent > 0 && RetentionOf(RetentionPercent, totals.Invoiced) > 0)
        {
            reasons.Add("retention");
        }

        if (totals.OpenOrders > 0)
        {
            reasons.Add("orders");
        }

        if (totals.Due != 0)
        {
            reasons.Add("due");
        }

        if (reasons.Count > 0)
        {
            return ProjectErrors.CannotClose(reasons);
        }

        Status = ProjectStatus.Closed;
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>R14: a closed project goes back to <c>handed-over</c>, nothing else changes.</summary>
    public Result Reopen(DateTimeOffset at, Guid? by)
    {
        if (Status != ProjectStatus.Closed)
        {
            return ProjectErrors.NotClosed;
        }

        Status = ProjectStatus.HandedOver;
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>Marks the root as changed although only its orders moved (ETag, audit, events, cache tags).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private void Assign(ProjectDraft d)
    {
        Name = d.Name.Trim();
        Site = d.Site.Trim();
        RetentionPercent = d.RetentionPercent;
        RetentionMonths = d.RetentionMonths;
        ExpectedHandover = d.ExpectedHandover;
        Notes = CrmRules.Clean(d.Notes);
    }
}

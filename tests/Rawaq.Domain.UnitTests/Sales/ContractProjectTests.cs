using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

public sealed class ContractProjectTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private static ContractProject New(decimal percent = 10m) =>
        ContractProject.Create("PRJ-2026-001", new ProjectDraft(Guid.NewGuid(), "برج السالمية", "السالمية", percent, 12, null, null)).Value;

    [Fact]
    public void A_retention_over_twenty_percent_or_a_short_name_fails_with_the_rule_names()
    {
        var result = ContractProject.Create("PRJ-1", new ProjectDraft(Guid.NewGuid(), "x", "السالمية", 25m, 12, null, null));

        Assert.Equal("Project.Invalid", result.Error.Code);
        Assert.Equal(["name", "retentionPercent"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
    }

    [Fact]
    public void The_retention_is_a_rounded_percentage_of_the_invoiced_total()
    {
        Assert.Equal(150m, ContractProject.RetentionOf(10m, 1500m));
        Assert.Equal(0.333m, ContractProject.RetentionOf(3.33m, 10m));
    }

    [Fact]
    public void Handover_is_from_active_only_and_not_in_the_future_and_sets_the_due_date()
    {
        var project = New();

        Assert.Equal("Project.HandoverInFuture", project.Handover(Today.AddDays(1), Today, Now, null).Error.Code);
        Assert.True(project.Handover(Today, Today, Now, null).IsSuccess);
        Assert.Equal(Today.AddMonths(12), project.RetentionDueOn);
        Assert.Equal("Project.NotActive", project.Handover(Today, Today, Now, null).Error.Code);
    }

    [Fact]
    public void Release_is_once_and_early_only_when_asked()
    {
        var project = New();
        Assert.Equal("Project.NotHandedOver", project.ReleaseRetention(Today, true, 100m, Today, Now, null).Error.Code);
        project.Handover(Today, Today, Now, null);

        Assert.Equal("Project.RetentionNotDue", project.ReleaseRetention(Today, false, 100m, Today, Now, null).Error.Code);
        Assert.True(project.ReleaseRetention(Today, true, 100m, Today, Now, null).IsSuccess);
        Assert.Equal(100m, project.RetentionReleasedAmount);
        Assert.Equal("Project.RetentionAlreadyReleased", project.ReleaseRetention(Today, true, 100m, Today, Now, null).Error.Code);
        Assert.Equal("Project.RetentionReleased", project.Update(new ProjectDraft(project.CustomerId, "برج", "السالمية", 5m, 12, null, null), false, Now, null).Error.Code);
    }

    [Fact]
    public void Close_lists_what_blocks_it_and_reopen_goes_back_to_handed_over()
    {
        var project = New();
        project.Handover(Today, Today, Now, null);

        var refused = project.Close(new ProjectTotals(2, 1000m, 1000m, 400m, 1), Now, null);
        project.ReleaseRetention(Today, true, 100m, Today, Now, null);
        var closed = project.Close(new ProjectTotals(2, 1000m, 1000m, 1000m, 0), Now, null);

        Assert.Equal(["retention", "orders", "due"], (IReadOnlyList<string>)refused.Error.Extensions!["reasons"]!);
        Assert.True(closed.IsSuccess);
        Assert.Equal("Project.Closed", project.CanTakeOrders().Error.Code);
        Assert.True(project.Reopen(Now, null).IsSuccess);
        Assert.Equal(ProjectStatus.HandedOver, project.Status);
        Assert.Equal("Project.NotClosed", project.Reopen(Now, null).Error.Code);
    }

    [Fact]
    public void A_contractor_base_price_is_fixed_then_discount_then_catalogue()
    {
        Assert.Equal((55m, PriceSource.Fixed), ContractorPricing.BasePrice(55m, 10m, 64m));
        Assert.Equal((57.6m, PriceSource.Discount), ContractorPricing.BasePrice(null, 10m, 64m));
        Assert.Equal((64m, PriceSource.Catalog), ContractorPricing.BasePrice(null, 0m, 64m));
    }

    [Fact]
    public void The_terms_rules_are_named()
    {
        var failed = ContractorTerms.FailedRules(new ContractorTermsDraft(60m, 25m, 200, new string('n', 301)));

        Assert.Equal(["discount", "retention", "days", "notes"], failed);
    }
}

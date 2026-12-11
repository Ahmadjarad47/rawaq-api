using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 21 R1, R5, R7 to R12, R15 to R17: the header rules, the replace by client id, the status flow, and the grouping and the split of the openings.</summary>
public sealed class SurveyTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);
    private static readonly SizeLimits Limits = new(60, 150, 180, 260);
    private static readonly Guid Product = Guid.NewGuid();

    private static SurveyDraft Header(string? name = "أحمد العنزي", string? phone = "+965 9955 1234", string? address = "قطعة 3", DateOnly? visit = null) =>
        new(null, null, null, name, phone, address, "حولي", visit ?? Today.AddDays(1), null, "خالد", null);

    private static SurveyOpeningDraft Opening(
        Guid? clientId = null, string label = "غرفة", int width = 90, int height = 210, int qty = 1, Guid? product = null, string? color = "oak", OpeningDirection direction = OpeningDirection.LeftIn, string[]? accessories = null) =>
        new(clientId, label, width, height, 20, direction, product ?? Product, color, accessories, qty, null);

    private static Survey NewSurvey(params SurveyOpeningDraft[] openings) => Survey.Create(Survey.FormatNo(2026, 1), Header(), openings, Today).Value;

    [Fact]
    public void The_number_is_srv_year_and_five_digits() => Assert.Equal("SRV-2026-00012", Survey.FormatNo(2026, 12));

    [Fact]
    public void R1_every_failed_header_rule_is_named()
    {
        var result = Survey.Validate(Header("ا", "123", "", Today.AddDays(400)), Today);

        Assert.True(result.IsFailure);
        Assert.Equal("Survey.Invalid", result.Error.Code);
        Assert.Equal(["name", "phone", "address", "visitDate"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
        Assert.True(Survey.Validate(Header(), Today).IsSuccess);
    }

    [Theory]
    [InlineData(29, 210, false)]
    [InlineData(30, 1000, true)]
    [InlineData(90, 1001, false)]
    public void R5_the_size_must_be_physical(int width, int height, bool valid) => Assert.Equal(valid, SurveyOpening.IsValid(Opening(width: width, height: height)));

    [Fact]
    public void R5_a_repeated_client_id_or_more_than_100_openings_is_refused()
    {
        var id = Guid.NewGuid();

        Assert.Equal([2], Survey.InvalidOpenings([Opening(id), Opening(id)]));
        Assert.True(Survey.Create("n", Header(), [.. Enumerable.Range(0, 101).Select(_ => Opening())], Today).IsFailure);
        Assert.True(Survey.Create("n", Header(), [.. Enumerable.Range(0, 100).Select(_ => Opening())], Today).IsSuccess);
    }

    [Fact]
    public void R7_a_replace_keeps_the_named_openings_drops_the_missing_and_adds_the_new()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var survey = NewSurvey(Opening(a, "أ"), Opening(b, "ب"), Opening(c, "ج"));
        var kept = survey.Openings.Single(o => o.ClientId == a).Id;

        var result = survey.Replace(Header(), [Opening(b, "ب2"), Opening(a, "أ2"), Opening(Guid.NewGuid(), "د")], Today, DateTimeOffset.UtcNow, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(["ب2", "أ2", "د"], survey.Openings.OrderBy(o => o.Position).Select(o => o.Label));
        Assert.Equal(kept, survey.Openings.Single(o => o.ClientId == a).Id);
        Assert.DoesNotContain(survey.Openings, o => o.ClientId == c);
    }

    [Fact]
    public void R8_the_submit_needs_openings_inside_the_limits_and_lists_the_ones_outside()
    {
        var empty = NewSurvey();
        var outside = NewSurvey(Opening(), Opening(width: 300, height: 300), Opening(width: 120, height: 200));

        Assert.Equal("Survey.NoOpenings", empty.Submit(Limits, DateTimeOffset.UtcNow).Error.Code);
        var refused = outside.Submit(Limits, DateTimeOffset.UtcNow);
        Assert.Equal("Survey.SizeOutOfRange", refused.Error.Code);
        Assert.Equal([1, 2], (IReadOnlyList<int>)refused.Error.Extensions!["openings"]!);
        Assert.Equal(SurveyStatus.Draft, outside.Status);

        var ok = NewSurvey(Opening(width: 100, height: 230));
        Assert.True(ok.Submit(Limits, DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal(SurveyStatus.Submitted, ok.Status);
        Assert.Equal("Survey.NotDraft", ok.Submit(Limits, DateTimeOffset.UtcNow).Error.Code);
    }

    [Fact]
    public void R9_to_R17_the_status_flow()
    {
        var survey = NewSurvey(Opening(width: 100, height: 230));
        Assert.Equal("Survey.NotSubmitted", survey.Reopen().Error.Code);
        Assert.Equal("Survey.NotSubmitted", survey.CanConvert().Error.Code);
        Assert.True(survey.CanDelete().IsSuccess);

        survey.Submit(Limits, DateTimeOffset.UtcNow);
        Assert.False(survey.CanDelete().IsSuccess);
        Assert.True(survey.Reopen().IsSuccess);
        survey.Submit(Limits, DateTimeOffset.UtcNow);
        Assert.True(survey.MarkConverted(DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal("Survey.AlreadyConverted", survey.MarkConverted(DateTimeOffset.UtcNow).Error.Code);
        Assert.Equal("Survey.NotCancellable", survey.Cancel(DateTimeOffset.UtcNow).Error.Code);
        Assert.Equal("Survey.NotEditable", survey.Replace(Header(), [], Today, DateTimeOffset.UtcNow, null).Error.Code);

        var other = NewSurvey();
        Assert.True(other.Cancel(DateTimeOffset.UtcNow).IsSuccess);
        Assert.True(other.CanDelete().IsSuccess);
    }

    [Fact]
    public void R10_openings_without_an_active_product_or_a_colour_are_incomplete()
    {
        var other = Guid.NewGuid();
        var survey = NewSurvey(Opening(), Opening(color: null), Opening(product: other), new SurveyOpeningDraft(null, "بدون", 90, 210, null, OpeningDirection.Sliding, null, null, null, 1, null));

        Assert.Equal([2, 3, 4], survey.IncompleteOpenings(new HashSet<Guid> { Product }));
    }

    [Fact]
    public void R11_identical_openings_become_one_line_whatever_their_direction_and_wall_and_the_order_is_the_first_opening()
    {
        var survey = NewSurvey(
            Opening(direction: OpeningDirection.LeftIn),
            Opening(width: 100, height: 220),
            Opening(direction: OpeningDirection.Sliding, qty: 2),
            Opening(accessories: ["handle", "lock"]),
            Opening(accessories: ["lock", "handle", "lock"]),
            Opening(accessories: []),
            Opening(color: "white"));

        var groups = SurveyGrouping.Group(survey.Openings);

        Assert.Equal([3, 1, 2, 1, 1], groups.Select(g => g.Qty));
        Assert.Equal([1, 2, 4, 6, 7], groups.Select(g => (int)g.Openings[0].Position));
        Assert.Equal(["handle", "lock"], groups[2].AccessoryCodes);
        Assert.Null(groups[0].AccessoryCodes);
    }

    [Fact]
    public void R11_a_group_never_passes_the_quote_line_quantity()
    {
        var survey = NewSurvey([.. Enumerable.Range(0, 11).Select(_ => Opening(qty: 50))]);

        Assert.Equal([500, 50], SurveyGrouping.Group(survey.Openings).Select(g => g.Qty));
    }

    [Fact]
    public void R12_the_groups_split_into_quotes_of_at_most_ten_lines()
    {
        Assert.Equal([10, 4], Split(14));
        Assert.Equal([10], Split(10));
        Assert.Equal([10, 10, 5], Split(25));
        Assert.Empty(Split(0));
        Assert.Equal(Quote.MaxLines, 10);

        static int[] Split(int groups)
        {
            var survey = NewSurvey([.. Enumerable.Range(0, groups).Select(i => Opening(width: 60 + i))]);
            return [.. SurveyGrouping.Split(SurveyGrouping.Group(survey.Openings)).Select(q => q.Count)];
        }
    }

    [Fact]
    public void R14_a_survey_quote_starts_contacted_and_linked()
    {
        var line = new QuoteLineDraft(Product, "باب", "Door", "WPVC", "plain", "oak", 90, 210, 1, 50m, []);
        var surveyId = Guid.NewGuid();

        var quote = Quote.Create("Q-0003", new QuoteDraft("أحمد العنزي", "+965 9955 1234", null, "حولي", "ملاحظة", QuoteSource.Survey, null), [line], DateTimeOffset.UtcNow, surveyId).Value;

        Assert.Equal(QuoteStatus.Contacted, quote.Status);
        Assert.Equal(QuoteSource.Survey, quote.Source);
        Assert.Equal(surveyId, quote.SurveyId);
        Assert.True(Quote.Create("Q-0004", new QuoteDraft("أحمد", "+965 9955 1234", null, null, null, QuoteSource.Survey, null), [], DateTimeOffset.UtcNow, surveyId).IsFailure);
    }
}

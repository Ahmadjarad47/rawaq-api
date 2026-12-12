using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

/// <summary>R1, R2, R7, R9, R10, R13, R16: pricing, the totals, the number format, the status transitions and the delete rule.</summary>
public sealed class QuoteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 12, 7);

    private static QuoteStatusChange Change(DateTimeOffset now, string? reason = null, string? note = null) => new(now, Today, 2, reason, note);

    private static QuoteDraft Designer() => new("زبون", "+965 9955 1234", null, "حولي", null, QuoteSource.Configurator, null);

    private static QuoteLineDraft Line(int qty = 2, decimal unit = 75m, params decimal[] accessories) => new(
        Guid.NewGuid(), "باب", "Door", "WPVC", "plain", "white", 100, 230, qty, unit,
        [.. accessories.Select((p, i) => new QuoteAccessoryDraft("a" + i, "إكسسوار", "Accessory", p))]);

    [Fact]
    public void R7_the_example_of_the_spec_prices_to_75()
    {
        Assert.Equal(75.0m, QuotePricing.ScaledUnitPrice(64m, 100, 230, 90, 210));
        Assert.Equal(64m, QuotePricing.ScaledUnitPrice(64m, 80, 200, 90, 210));
        Assert.Equal(64m, QuotePricing.ScaledUnitPrice(64m, 90, 210, 90, 210));
    }

    [Theory]
    [InlineData(74.885, 75.0)]
    [InlineData(74.74, 74.5)]
    [InlineData(74.75, 75.0)]
    [InlineData(74.24, 74.0)]
    [InlineData(0.25, 0.5)]
    [InlineData(0.24, 0.0)]
    public void R7_rounds_to_the_nearest_half_dinar_and_halves_go_up(double value, double expected) =>
        Assert.Equal((decimal)expected, QuotePricing.RoundHalf(value));

    [Fact]
    public void R7_the_size_factor_never_goes_below_one_and_follows_the_08_power()
    {
        Assert.Equal(1.0, QuotePricing.SizeFactor(60, 180, 90, 210));
        Assert.Equal(Math.Pow(2.0, 0.8), QuotePricing.SizeFactor(180, 210, 90, 210), 10);
    }

    [Fact]
    public void R9_the_line_total_the_quote_total_and_the_door_count_come_from_the_lines()
    {
        var quote = Quote.Create("Q-0003", Designer(), [Line(2, 75m, 6m, 8m, 4m), Line(3, 64m)], Now).Value;

        Assert.Equal((75m + 18m) * 2 + 64m * 3, quote.Total);
        Assert.Equal(5, quote.DoorCount);
        Assert.Equal(18m, quote.Lines.First().AccessoriesPerDoor);
        Assert.Equal(186m, quote.Lines.First().LineTotal);
        Assert.Equal([(short)1, (short)2], quote.Lines.Select(l => l.LineNo));
        Assert.Equal(QuoteStatus.New, quote.Status);
        Assert.Equal(Now, quote.StatusChangedAt);
    }

    [Theory]
    [InlineData(1, "Q-0001")]
    [InlineData(2, "Q-0002")]
    [InlineData(9999, "Q-9999")]
    [InlineData(10000, "Q-10000")]
    public void R10_the_number_has_four_digits_at_least_and_grows_after_9999(long number, string expected) =>
        Assert.Equal(expected, Quote.FormatNo(number));

    [Fact]
    public void R2_a_contact_request_has_no_lines_and_a_message_and_a_designer_request_has_one_to_ten_lines()
    {
        var contact = Designer() with { Source = QuoteSource.Contact, Notes = "رسالة" };

        Assert.True(Quote.Validate(contact, 0).IsSuccess);
        Assert.Equal(QuoteErrors.LinesForSource, Quote.Validate(contact with { Notes = " " }, 0).Error);
        Assert.Equal(QuoteErrors.LinesForSource, Quote.Validate(contact, 1).Error);
        Assert.Equal(QuoteErrors.LinesForSource, Quote.Validate(Designer(), 0).Error);
        Assert.True(Quote.Validate(Designer(), 10).IsSuccess);
        Assert.Equal(QuoteErrors.LinesForSource, Quote.Validate(Designer(), 11).Error);
    }

    [Fact]
    public void R1_the_phone_needs_eight_digits_and_the_name_is_required()
    {
        Assert.Equal(QuoteErrors.CustomerInvalid, Quote.Validate(Designer() with { Phone = "1234567" }, 1).Error);
        Assert.Equal(QuoteErrors.CustomerInvalid, Quote.Validate(Designer() with { CustomerName = " " }, 1).Error);
        Assert.Equal(QuoteErrors.CustomerInvalid, Quote.Validate(Designer() with { Email = "x@y" }, 1).Error);
        Assert.True(Quote.Validate(Designer() with { Phone = "9955 1234" }, 1).IsSuccess);
    }

    [Theory]
    [InlineData(QuoteStatus.New, QuoteStatus.Contacted, true)]
    [InlineData(QuoteStatus.New, QuoteStatus.Lost, true)]
    [InlineData(QuoteStatus.Contacted, QuoteStatus.Lost, true)]
    [InlineData(QuoteStatus.Lost, QuoteStatus.Contacted, true)]
    [InlineData(QuoteStatus.Contacted, QuoteStatus.New, false)]
    [InlineData(QuoteStatus.Lost, QuoteStatus.New, false)]
    public void R13_only_the_listed_transitions_are_allowed(QuoteStatus from, QuoteStatus to, bool allowed)
    {
        var quote = AtStatus(from);

        var result = quote.ChangeStatus(to, Change(Now.AddHours(1), to == QuoteStatus.Lost ? "price" : null), out var changed);

        Assert.Equal(allowed, result.IsSuccess);
        Assert.Equal(allowed, changed);
        Assert.Equal(allowed ? to : from, quote.Status);
        if (!allowed)
        {
            Assert.Equal(QuoteErrors.InvalidTransition, result.Error);
        }
    }

    [Fact]
    public void R13_the_same_status_changes_nothing_and_converted_is_for_the_conversion_only()
    {
        var quote = AtStatus(QuoteStatus.Contacted);

        Assert.True(quote.ChangeStatus(QuoteStatus.Contacted, Change(Now.AddHours(1)), out var changed).IsSuccess);
        Assert.False(changed);
        Assert.Equal(Now, quote.StatusChangedAt);
        Assert.Equal(QuoteErrors.UseConvert, quote.ChangeStatus(QuoteStatus.Converted, Change(Now), out _).Error);
        Assert.Equal(QuoteErrors.UseConvert, AtStatus(QuoteStatus.New).ChangeStatus(QuoteStatus.Converted, Change(Now), out _).Error);
    }

    [Fact]
    public void R16_only_new_and_lost_quotes_can_be_deleted()
    {
        Assert.True(AtStatus(QuoteStatus.New).CanDelete().IsSuccess);
        Assert.True(AtStatus(QuoteStatus.Lost).CanDelete().IsSuccess);
        Assert.Equal(QuoteErrors.CannotDelete, AtStatus(QuoteStatus.Contacted).CanDelete().Error);
    }

    private static Quote AtStatus(QuoteStatus status)
    {
        var quote = Quote.Create("Q-0001", Designer(), [Line()], Now).Value;
        switch (status)
        {
            case QuoteStatus.Contacted:
                quote.ChangeStatus(QuoteStatus.Contacted, Change(Now), out _);
                break;
            case QuoteStatus.Lost:
                quote.ChangeStatus(QuoteStatus.Lost, Change(Now, "price"), out _);
                break;
        }

        return quote;
    }
}

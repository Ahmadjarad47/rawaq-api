using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.UnitTests.Crm;

/// <summary>R1 to R3, R6, R7, R9: customer and contact input rules, phone matching, search normalisation.</summary>
public sealed class CrmRulesTests
{
    private static CustomerDraft Draft() => new("شركة النور", "contractor", "+965 2200 3300", "a@b.co", "حولي", CustomerStatus.Active, null);

    [Fact]
    public void R1_a_customer_needs_a_name_up_to_150_and_a_phone_with_7_digits()
    {
        Assert.Equal(CustomerErrors.NameInvalid, Customer.Validate(Draft() with { Name = " " }).Error);
        Assert.Equal(CustomerErrors.NameInvalid, Customer.Validate(Draft() with { Name = new string('أ', 151) }).Error);
        Assert.True(Customer.Validate(Draft() with { Name = new string('أ', 150) }).IsSuccess);
        Assert.Equal(CustomerErrors.PhoneInvalid, Customer.Validate(Draft() with { Phone = "12-34" }).Error);
        Assert.Equal(CustomerErrors.PhoneInvalid, Customer.Validate(Draft() with { Phone = "123456" }).Error);
        Assert.True(Customer.Validate(Draft() with { Phone = "12-345-67" }).IsSuccess);
    }

    [Theory]
    [InlineData("x@y", false)]
    [InlineData("a b@c.d", false)]
    [InlineData("x@y.z", true)]
    [InlineData("name@mail.example", true)]
    public void R2_the_email_has_the_front_end_shape(string email, bool valid) =>
        Assert.Equal(valid, Customer.Validate(Draft() with { Email = email }).IsSuccess);

    [Fact]
    public void Text_fields_are_trimmed_and_empty_optional_ones_become_null()
    {
        var customer = Customer.Create(Draft() with { Name = "  نور  ", Email = " ", City = "", Notes = "  " }).Value;

        Assert.Equal("نور", customer.Name);
        Assert.Null(customer.Email);
        Assert.Null(customer.City);
        Assert.Null(customer.Notes);
    }

    [Fact]
    public void R6_a_contact_needs_a_name_and_a_phone_with_7_digits()
    {
        Assert.Equal(ContactErrors.NameInvalid, Contact.Validate(new ContactDraft("", "9912 3456", null, null, null)).Error);
        Assert.Equal(ContactErrors.PhoneInvalid, Contact.Validate(new ContactDraft("x", "123", null, null, null)).Error);
        Assert.Equal(ContactErrors.FieldsInvalid, Contact.Validate(new ContactDraft("x", "9912 3456", new string('a', 81), null, null)).Error);
        Assert.True(Contact.Validate(new ContactDraft("x", "9912 3456", "r", "c", "n")).IsSuccess);
    }

    [Theory]
    [InlineData("99123456", new[] { "99123456", "96599123456" })]
    [InlineData("+965 9912 3456", new[] { "96599123456", "99123456" })]
    [InlineData("0096599123456", new[] { "0096599123456", "96599123456", "99123456" })]
    [InlineData("2245-1100", new[] { "22451100", "96522451100" })]
    [InlineData("1234567", new[] { "1234567" })]
    public void R7_a_phone_gives_its_candidates(string phone, string[] expected) =>
        Assert.Equal(expected.Order(), PhoneKey.Candidates(phone).Order());

    [Fact]
    public void R7_no_digits_means_no_candidates() => Assert.Empty(PhoneKey.Candidates("abc"));

    [Theory]
    [InlineData("أسامة", "اسامه")]
    [InlineData("إبراهيم", "ابراهيم")]
    [InlineData("آمنة", "امنه")]
    [InlineData("مصطفى", "مصطفي")]
    [InlineData("  Gulf  ", "gulf")]
    public void R9_the_search_text_is_normalised(string text, string expected) => Assert.Equal(expected, ArabicSearch.Normalize(text));

    [Fact]
    public void R9_the_normalisation_is_the_same_translation_the_database_column_uses()
    {
        Assert.Equal("translate(lower(name), 'أإآٱىة" + ArabicSearch.Removed + "', 'اااايه')", ArabicSearch.SqlTranslate("name"));
        Assert.Equal(ArabicSearch.From.Length, ArabicSearch.To.Length);
    }

    [Theory]
    [InlineData("أَحْمَد", "احمد")]
    [InlineData("محمّد", "محمد")]
    [InlineData("احـــمد", "احمد")]
    [InlineData("رَحْمٰن", "رحمن")]
    [InlineData("مُصْطَفَى", "مصطفي")]
    public void Spec14_R5_the_tashkeel_the_dagger_alef_and_the_tatweel_are_removed(string text, string expected) =>
        Assert.Equal(expected, ArabicSearch.Normalize(text));
}

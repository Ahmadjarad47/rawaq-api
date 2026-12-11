using Rawaq.Domain.Common;

namespace Rawaq.Domain.UnitTests.Common;

/// <summary>Spec 13 section 6.2: the amount of a receipt in words, Arabic with the number grammar and English.</summary>
public sealed class AmountInWordsTests
{
    [Theory]
    [InlineData(0, "صفر دينار كويتي فقط لا غير")]
    [InlineData(1, "دينار كويتي واحد فقط لا غير")]
    [InlineData(2, "ديناران كويتيان فقط لا غير")]
    [InlineData(3, "ثلاثة دنانير كويتية فقط لا غير")]
    [InlineData(10, "عشرة دنانير كويتية فقط لا غير")]
    [InlineData(11, "أحد عشر ديناراً كويتياً فقط لا غير")]
    [InlineData(12, "اثنا عشر ديناراً كويتياً فقط لا غير")]
    [InlineData(21, "واحد وعشرون ديناراً كويتياً فقط لا غير")]
    [InlineData(99, "تسعة وتسعون ديناراً كويتياً فقط لا غير")]
    [InlineData(100, "مئة دينار كويتي فقط لا غير")]
    [InlineData(200, "مئتا دينار كويتي فقط لا غير")]
    [InlineData(500, "خمسمئة دينار كويتي فقط لا غير")]
    [InlineData(520, "خمسمئة وعشرون ديناراً كويتياً فقط لا غير")]
    [InlineData(303, "ثلاثمئة وثلاثة دنانير كويتية فقط لا غير")]
    [InlineData(1000, "ألف دينار كويتي فقط لا غير")]
    [InlineData(2000, "ألفا دينار كويتي فقط لا غير")]
    [InlineData(2520, "ألفان وخمسمئة وعشرون ديناراً كويتياً فقط لا غير")]
    [InlineData(3000, "ثلاثة آلاف دينار كويتي فقط لا غير")]
    [InlineData(11000, "أحد عشر ألفاً دينار كويتي فقط لا غير")]
    [InlineData(1_250_000, "مليون ومئتان وخمسون ألفاً دينار كويتي فقط لا غير")]
    public void Arabic_dinars_follow_the_grammar_of_the_counted_noun(double amount, string expected) =>
        Assert.Equal(expected, AmountInWords.Arabic((decimal)amount));

    [Theory]
    [InlineData(0.001, "فلس واحد فقط لا غير")]
    [InlineData(0.002, "فلسان فقط لا غير")]
    [InlineData(0.005, "خمسة فلوس فقط لا غير")]
    [InlineData(0.250, "مئتان وخمسون فلساً فقط لا غير")]
    [InlineData(0.500, "خمسمئة فلس فقط لا غير")]
    [InlineData(0.200, "مئتا فلس فقط لا غير")]
    [InlineData(520.250, "خمسمئة وعشرون ديناراً كويتياً ومئتان وخمسون فلساً فقط لا غير")]
    [InlineData(120.500, "مئة وعشرون ديناراً كويتياً وخمسمئة فلس فقط لا غير")]
    [InlineData(1.001, "دينار كويتي واحد وفلس واحد فقط لا غير")]
    public void Arabic_fils_follow_the_dinars_with_the_same_rules(double amount, string expected) =>
        Assert.Equal(expected, AmountInWords.Arabic((decimal)amount));

    [Fact]
    public void The_amount_is_rounded_to_three_decimals_away_from_zero() =>
        Assert.Equal(AmountInWords.Arabic(10.001m), AmountInWords.Arabic(10.0005m));

    [Fact]
    public void A_negative_amount_is_a_programming_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AmountInWords.Arabic(-1m));

    [Theory]
    [InlineData(0, "Zero Kuwaiti dinars only")]
    [InlineData(1, "One Kuwaiti dinar only")]
    [InlineData(520, "Five hundred and twenty Kuwaiti dinars only")]
    [InlineData(1005, "One thousand and five Kuwaiti dinars only")]
    [InlineData(2520, "Two thousand five hundred and twenty Kuwaiti dinars only")]
    [InlineData(21, "Twenty-one Kuwaiti dinars only")]
    [InlineData(0.001, "One fil only")]
    [InlineData(120.5, "One hundred and twenty Kuwaiti dinars and five hundred fils only")]
    [InlineData(1_000_000, "One million Kuwaiti dinars only")]
    public void English_words_use_dinars_and_fils(double amount, string expected) =>
        Assert.Equal(expected, AmountInWords.English((decimal)amount));
}

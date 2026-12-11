using System.Text;

namespace Rawaq.Domain.Common;

/// <summary>
/// A Kuwaiti dinar amount written in words for the receipt (spec 13 section 6.2): dinars and fils, with the Arabic number grammar the counted noun needs
/// (<c>ديناران</c>, <c>ثلاثة دنانير</c>, <c>أحد عشر ديناراً</c>, <c>مئة دينار</c>) and the English equivalent. Pure: the same amount always gives the same text.
/// The amount is rounded to three decimals (a fil is a thousandth of a dinar) and must not be negative.
/// </summary>
public static class AmountInWords
{
    private static readonly string[] ArOnes =
    [
        "صفر", "واحد", "اثنان", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة", "عشرة",
        "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر",
    ];

    private static readonly string[] ArTens = ["", "", "عشرون", "ثلاثون", "أربعون", "خمسون", "ستون", "سبعون", "ثمانون", "تسعون"];

    private static readonly string[] ArHundreds = ["", "مئة", "مئتان", "ثلاثمئة", "أربعمئة", "خمسمئة", "ستمئة", "سبعمئة", "ثمانمئة", "تسعمئة"];

    private static readonly string[] EnOnes =
    [
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    ];

    private static readonly string[] EnTens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <summary>For example <c>خمسمئة وعشرون ديناراً كويتياً وخمسمئة فلس فقط لا غير</c>.</summary>
    public static string Arabic(decimal amount)
    {
        var (dinars, fils) = Split(amount);
        var parts = new List<string>();
        if (dinars > 0 || fils == 0)
        {
            parts.Add(dinars == 0 ? "صفر دينار كويتي" : ArabicCounted(dinars, "دينار كويتي", "ديناران كويتيان", "دنانير كويتية", "ديناراً كويتياً", "دينار كويتي"));
        }

        if (fils > 0)
        {
            parts.Add(ArabicCounted(fils, "فلس", "فلسان", "فلوس", "فلساً", "فلس"));
        }

        return string.Join(" و", parts) + " فقط لا غير";
    }

    /// <summary>For example <c>Five hundred and twenty Kuwaiti dinars and two hundred and fifty fils only</c>.</summary>
    public static string English(decimal amount)
    {
        var (dinars, fils) = Split(amount);
        var parts = new List<string>();
        if (dinars > 0 || fils == 0)
        {
            parts.Add(EnglishWords(dinars) + (dinars == 1 ? " Kuwaiti dinar" : " Kuwaiti dinars"));
        }

        if (fils > 0)
        {
            parts.Add(EnglishWords(fils) + (fils == 1 ? " fil" : " fils"));
        }

        var text = string.Join(" and ", parts) + " only";
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static (long Dinars, long Fils) Split(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var thousandths = (long)decimal.Round(amount * 1000m, 0, MidpointRounding.AwayFromZero);
        return (thousandths / 1000, thousandths % 1000);
    }

    /// <summary>The number and the noun it counts: one and two take their own noun form, 3 to 10 the plural, 11 to 99 the singular accusative, the rest the singular genitive.</summary>
    private static string ArabicCounted(long n, string one, string two, string plural, string accusative, string genitive)
    {
        if (n == 1)
        {
            return one + " واحد";
        }

        if (n == 2)
        {
            return two;
        }

        var last = n % 100;
        var noun = last is >= 3 and <= 10 ? plural : last is >= 11 ? accusative : genitive;

        // 200, 2000 and 2000000 directly before the noun drop the final nun of the dual: مئتا دينار.
        var words = n switch
        {
            200 => "مئتا",
            2000 => "ألفا",
            2_000_000 => "مليونا",
            _ => ArabicWords(n),
        };
        return words + " " + noun;
    }

    private static string ArabicWords(long n)
    {
        var parts = new List<string>();
        var millions = n / 1_000_000;
        var thousands = n / 1000 % 1000;
        var rest = n % 1000;
        if (millions > 0)
        {
            parts.Add(Group(millions, "مليون", "مليونان", "ملايين", "مليوناً"));
        }

        if (thousands > 0)
        {
            parts.Add(Group(thousands, "ألف", "ألفان", "آلاف", "ألفاً"));
        }

        if (rest > 0)
        {
            parts.Add(ArabicUnder1000(rest));
        }

        return string.Join(" و", parts);

        static string Group(long g, string one, string two, string plural, string accusative)
        {
            if (g == 1)
            {
                return one;
            }

            if (g == 2)
            {
                return two;
            }

            var last = g % 100;
            return ArabicUnder1000(g) + " " + (last is >= 3 and <= 10 ? plural : last >= 11 ? accusative : one);
        }
    }

    private static string ArabicUnder1000(long n)
    {
        var parts = new List<string>();
        if (n >= 100)
        {
            parts.Add(ArHundreds[n / 100]);
        }

        var last = n % 100;
        if (last > 0 && last < 20)
        {
            parts.Add(ArOnes[last]);
        }
        else if (last >= 20)
        {
            if (last % 10 > 0)
            {
                parts.Add(ArOnes[last % 10]);
            }

            parts.Add(ArTens[last / 10]);
        }

        return string.Join(" و", parts);
    }

    private static string EnglishWords(long n)
    {
        if (n == 0)
        {
            return EnOnes[0];
        }

        var parts = new List<string>();
        var millions = n / 1_000_000;
        var thousands = n / 1000 % 1000;
        var rest = n % 1000;
        if (millions > 0)
        {
            parts.Add(EnglishUnder1000(millions) + " million");
        }

        if (thousands > 0)
        {
            parts.Add(EnglishUnder1000(thousands) + " thousand");
        }

        if (rest > 0)
        {
            // "one thousand and five", "two million and fifty": a small tail after a larger group takes "and".
            parts.Add(EnglishUnder1000(rest));
        }

        var text = new StringBuilder(parts[0]);
        for (var i = 1; i < parts.Count; i++)
        {
            var isLast = i == parts.Count - 1;
            var tail = parts[i];
            var needsAnd = isLast && rest > 0 && rest < 100;
            text.Append(needsAnd ? " and " : " ").Append(tail);
        }

        return text.ToString();
    }

    private static string EnglishUnder1000(long n)
    {
        var text = new StringBuilder();
        if (n >= 100)
        {
            text.Append(EnOnes[n / 100]).Append(" hundred");
            if (n % 100 > 0)
            {
                text.Append(" and ");
            }
        }

        var last = n % 100;
        if (last > 0 && last < 20)
        {
            text.Append(EnOnes[last]);
        }
        else if (last >= 20)
        {
            text.Append(EnTens[last / 10]);
            if (last % 10 > 0)
            {
                text.Append('-').Append(EnOnes[last % 10]);
            }
        }

        return text.ToString();
    }
}

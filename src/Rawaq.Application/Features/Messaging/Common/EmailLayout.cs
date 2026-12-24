using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>
/// The HTML of every e-mail, in the look of the public site: charcoal #1C1C1A and linen #F2EDE4, hairlines, square corners. Tables and inline styles only, because mail programs drop the rest.
/// The text stays the one of the template (frozen in the message); a link to our own site in it becomes the button, and a stage message gets the stage bar.
/// </summary>
public static partial class EmailLayout
{
    /// <summary>The logo as the mail attaches it.</summary>
    public const string LogoCid = "rawaq-logo";

    private const string Char = "#1C1C1A";
    private const string Linen = "#F2EDE4";
    private const string Muted = "#6B6A64";
    private const string Line = "#DDD6C9";

    private static readonly Dictionary<string, Look> Looks = new(StringComparer.Ordinal)
    {
        [TrackingTemplates.QuoteReceived] = new("وصلنا طلبك", "We have your request", null),
        [TrackingTemplates.InquiryReceived] = new("وصلتنا رسالتك", "We have your message", null),
        [TrackingTemplates.Link] = new("طلبك صار عندنا", "Your order is with us", OrderStages.Measure),
        [TrackingTemplates.Production] = new("أبوابك قيد التصنيع", "Your doors are being made", OrderStages.Production),
        [TrackingTemplates.Quality] = new("أبوابك في فحص الجودة", "Your doors are in quality check", OrderStages.Quality),
        [TrackingTemplates.Ready] = new("أبوابك جاهزة", "Your doors are ready", OrderStages.Ready),
        [TrackingTemplates.Delivery] = new("حُجز موعد التوصيل", "Your delivery is booked", null),
        [TrackingTemplates.Delivered] = new("وصلتك أبوابك", "Your doors have arrived", OrderStages.Delivered),
        [TrackingTemplates.Installation] = new("حُجز موعد التركيب", "Your installation is booked", null),
        [TrackingTemplates.Installed] = new("أبوابك في مكانها", "Your doors are in place", OrderStages.Installed),
    };

    public static string Render(string? templateCode, string lang, string subject, string body, EmailBrand brand, string logoSrc)
    {
        var en = lang == "en";
        var (dir, start, company) = en ? ("ltr", "left", brand.NameEn) : ("rtl", "right", brand.NameAr);
        var look = templateCode is not null && Looks.TryGetValue(templateCode, out var known) ? known : null;
        var title = look is null ? subject : en ? look.En : look.Ar;
        var (text, link) = SplitLink(body, brand.SiteUrl);
        var number = look is null ? null : DocumentNumber().Match(body) is { Success: true } m ? m.Value : null;
        var serif = "font-family:'Noto Naskh Arabic','Cormorant Garamond','Geeza Pro','Times New Roman',serif";
        var sans = "font-family:Tajawal,'Segoe UI',Tahoma,Arial,sans-serif";

        var html = new StringBuilder(6000);
        html.Append(CultureInfo.InvariantCulture, $"""
            <!doctype html>
            <html lang="{(en ? "en" : "ar")}" dir="{dir}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="color-scheme" content="light only"><meta name="supported-color-schemes" content="light"><title>{E(subject)}</title></head>
            <body style="margin:0;padding:0;background:{Linen};color:{Char}">
            <div style="display:none;max-height:0;overflow:hidden">{E(text.Length > 110 ? text[..110] : text)}</div>
            <table role="presentation" dir="{dir}" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{Linen}" style="background:{Linen}"><tr><td align="center" style="padding:24px 12px">
            <table role="presentation" dir="{dir}" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;border:1px solid {Line}">
            <tr><td bgcolor="{Char}" style="background:{Char};padding:28px 32px 36px;text-align:{start}">
            <table role="presentation" dir="{dir}" cellpadding="0" cellspacing="0" border="0"><tr>
            <td><img src="{E(logoSrc)}" width="52" height="52" alt="" style="display:block;border:0"></td>
            <td style="padding:0 12px;{serif};font-size:22px;color:{Linen}">{E(company)}</td></tr></table>
            """);
        if (number is not null)
        {
            html.Append(CultureInfo.InvariantCulture, $"""<p style="margin:34px 0 0;{sans};font-size:14px;color:#A29E95"><span dir="ltr">{E(number)}</span></p>""");
        }

        html.Append(CultureInfo.InvariantCulture, $"""<h1 style="margin:{(number is null ? 34 : 6)}px 0 0;{serif};font-weight:500;font-size:34px;line-height:1.45;color:{Linen}">{E(title)}</h1>""");
        if (look?.Stage is { } stage)
        {
            AppendStages(html, stage, en, sans);
        }

        html.Append(CultureInfo.InvariantCulture, $"""</td></tr><tr><td bgcolor="#FAF8F3" style="background:#FAF8F3;padding:32px;text-align:{start}">""");
        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            html.Append(CultureInfo.InvariantCulture, $"""<p style="margin:0 0 14px;{sans};font-size:17px;line-height:1.85;color:{Char}">{E(paragraph)}</p>""");
        }

        if (link is not null)
        {
            html.Append(CultureInfo.InvariantCulture, $"""
                <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin-top:14px"><tr><td bgcolor="{Char}" style="background:{Char}">
                <a href="{E(link)}" target="_blank" style="display:inline-block;padding:15px 34px;{sans};font-size:16px;font-weight:700;color:{Linen};text-decoration:none">{ButtonText(link, templateCode, en)}</a></td></tr></table>
                """);
        }

        html.Append(CultureInfo.InvariantCulture, $"""</td></tr><tr><td bgcolor="{Linen}" style="background:{Linen};border-top:1px solid {Line};padding:22px 32px;text-align:{start};{sans};font-size:14px;line-height:1.9;color:{Muted}">""");
        html.Append(CultureInfo.InvariantCulture, $"""<b style="color:{Char}">{E(company)}</b><br>""");
        var contacts = new List<string>();
        if (brand.Phone.Length > 0)
        {
            contacts.Add($"""<a href="tel:{E(brand.Phone.Replace(" ", string.Empty, StringComparison.Ordinal))}" style="color:{Muted};text-decoration:none"><span dir="ltr">{E(brand.Phone)}</span></a>""");
        }

        if (brand.Whatsapp.Length > 0)
        {
            contacts.Add($"""<a href="https://wa.me/{E(brand.Whatsapp)}" style="color:{Muted}">{(en ? "WhatsApp" : "واتساب")}</a>""");
        }

        if (brand.Email.Length > 0)
        {
            contacts.Add($"""<a href="mailto:{E(brand.Email)}" style="color:{Muted};white-space:nowrap"><span dir="ltr">{E(brand.Email)}</span></a>""");
        }

        html.Append(string.Join(" &nbsp;·&nbsp; ", contacts)).Append("</td></tr></table></td></tr></table></body></html>");
        return html.ToString();
    }

    /// <summary>Six segments filled up to the stage, then "stage 2 of 6: production" and what comes next. The words carry the meaning, the bar only repeats it.</summary>
    private static void AppendStages(StringBuilder html, int stage, bool en, string sans)
    {
        string Name(int s) => en ? OrderStages.Name(s).En : OrderStages.Name(s).Ar;
        html.Append("""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:26px"><tr>""");
        for (var i = 0; i < OrderStages.Count; i++)
        {
            var color = i <= stage ? Linen : "#474641";
            html.Append(CultureInfo.InvariantCulture, $"""<td width="16%" height="5" bgcolor="{color}" style="background:{color};height:5px;font-size:0;line-height:0">&nbsp;</td>""");
            if (i < OrderStages.Count - 1)
            {
                html.Append("""<td width="6" style="width:6px;font-size:0;line-height:0">&nbsp;</td>""");
            }
        }

        var where = en ? $"Stage {stage + 1} of {OrderStages.Count}" : $"المرحلة {stage + 1} من {OrderStages.Count}";
        html.Append(CultureInfo.InvariantCulture, $"""</tr></table><p style="margin:14px 0 0;{sans};font-size:15px;line-height:1.7;color:{Linen}"><b>{where}: {E(Name(stage))}</b>""");
        if (stage + 1 < OrderStages.Count)
        {
            html.Append(CultureInfo.InvariantCulture, $"""<br><span style="color:#A29E95">{(en ? "Next" : "التالي")}: {E(Name(stage + 1))}</span>""");
        }

        html.Append("</p>");
    }

    /// <summary>
    /// Takes the first link to our own site out of the text, with the few words that introduce it ("follow it here:"), because the button replaces both. A link to anywhere else stays as text: a button would vouch for it.
    /// </summary>
    private static (string Text, string? Link) SplitLink(string body, string siteUrl)
    {
        var match = Url().Matches(body).FirstOrDefault(m => m.Value.StartsWith(siteUrl + "/", StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            return (body, null);
        }

        var before = body[..match.Index];
        var cut = before.LastIndexOfAny(['.', '،', ',', '!', '؟', '?', '\n']);
        var lead = cut < 0 ? string.Empty : before[..cut].TrimEnd();
        var after = body[(match.Index + match.Length)..].TrimStart('.', ' ');
        if (lead.Length > 0 && !lead.EndsWith('.'))
        {
            lead += ".";
        }

        return ($"{lead} {after}".Trim(), match.Value);
    }

    private static string ButtonText(string link, string? templateCode, bool en) => templateCode switch
    {
        TrackingTemplates.Installed => en ? "Warranty and service" : "الضمان وطلب الصيانة",
        _ when link.Contains("/track/", StringComparison.Ordinal) => en ? "Follow your order" : "تابع طلبك",
        _ => en ? "Open the page" : "افتح الصفحة",
    };

    private static string E(string text) => WebUtility.HtmlEncode(text);

    [GeneratedRegex(@"https?://[^\s<>""]*[^\s<>"".,;:!?،؛)]")]
    private static partial Regex Url();

    [GeneratedRegex(@"\b(?:ORD|Q)-[0-9]+(?:-[0-9]+)?\b")]
    private static partial Regex DocumentNumber();

    /// <summary>The heading of a message and, for a stage message, the stage its bar shows.</summary>
    private sealed record Look(string Ar, string En, int? Stage);
}

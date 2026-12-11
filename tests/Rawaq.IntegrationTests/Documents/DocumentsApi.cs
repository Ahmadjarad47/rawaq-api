using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using UglyToad.PdfPig;

namespace Rawaq.IntegrationTests.Documents;

/// <summary>HTTP helpers and file readers so the part 13 scenarios read like the spec.</summary>
public static class DocumentsApi
{
    public static string Order(Guid id) => $"/api/v1/orders/{id}";

    public static Task<HttpResponseMessage> IssueAsync(HttpClient client, Guid id, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Order(id)}/invoice", etag);

    public static Task<HttpResponseMessage> InvoicePdfAsync(HttpClient client, Guid id, string? lang = null) =>
        client.GetAsync($"{Order(id)}/invoice.pdf" + (lang is null ? string.Empty : $"?lang={lang}"));

    public static Task<HttpResponseMessage> ReceiptPdfAsync(HttpClient client, Guid orderId, Guid paymentId, string? lang = null) =>
        client.GetAsync($"{Order(orderId)}/payments/{paymentId}/receipt.pdf" + (lang is null ? string.Empty : $"?lang={lang}"));

    /// <summary>The number of invoices or receipts taken so far this year (the counter row), 0 when none.</summary>
    public static async Task<long> CounterAsync(ApiFactory factory, string scope) =>
        await factory.CountAsync($"SELECT coalesce((SELECT value FROM numbering.counters WHERE scope = '{scope}' AND year = {OrdersApiYear()}), 0)");

    public static string OrdersApiYear() => Sales.OrdersApi.Today()[..4];

    /// <summary>All the text of a PDF, one string per page.</summary>
    public static IReadOnlyList<string> PdfPages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return [.. document.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))];
    }

    public static string PdfText(byte[] pdf) => string.Join("\n", PdfPages(pdf));

    /// <summary>
    /// True when the text of a PDF holds <paramref name="needle"/>. Arabic comes out of a PDF in presentation forms and in visual order (each word reversed), so both
    /// sides are normalised (NFKC, no spaces, direction marks or diacritics) and the needle is looked up forward and reversed. The lam-alef ligature is one glyph in the
    /// PDF, so a second round treats it as one symbol on both sides.
    /// </summary>
    public static bool Has(string pdfText, string needle) =>
        Contains(Normalize(pdfText, ligature: false), Normalize(needle, ligature: false)) || Contains(Normalize(pdfText, ligature: true), Normalize(needle, ligature: true));

    private static bool Contains(string text, string wanted) =>
        text.Contains(wanted, StringComparison.Ordinal) || text.Contains(new string([.. wanted.Reverse()]), StringComparison.Ordinal);

    private static string Normalize(string value, bool ligature)
    {
        var kept = value.Normalize(NormalizationForm.FormKC)
            .Where(c => !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.Format));
        var text = new string([.. kept]);
        return ligature ? text.Replace("لا", "Ⱡ", StringComparison.Ordinal) : text;
    }

    public static async Task<(HttpResponseMessage Response, byte[] Bytes)> ReadBytesAsync(HttpResponseMessage response) =>
        (response, await response.Content.ReadAsByteArrayAsync());

    public static XLWorkbook OpenWorkbook(byte[] bytes) => new(new MemoryStream(bytes));

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();
}

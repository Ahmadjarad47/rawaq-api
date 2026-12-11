using System.Net;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>S21.15 and S21.16: the survey sheet PDF (draft mark, number, the sizes, the cancelled refusal, the language).</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyPdfTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task S21_15_the_sheet_of_a_draft_is_a_pdf_with_the_draft_mark_the_number_and_every_size_and_a_cancelled_survey_is_409()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([SurveysApi.Opening("غرفة النوم", 93, 207, productId: plain, color: "oak"), SurveysApi.Opening("المخزن", 301, 305, "sliding")]));

        var response = await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(survey));
        var (_, bytes) = await DocumentsApi.ReadBytesAsync(response);
        var text = DocumentsApi.PdfText(bytes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains($"{SurveysApi.No(1)}.pdf", response.Content.Headers.ContentDisposition!.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4), StringComparison.Ordinal);
        Assert.True(DocumentsApi.Has(text, "مسودة"));
        Assert.True(DocumentsApi.Has(text, SurveysApi.No(1)));
        Assert.True(DocumentsApi.Has(text, "93"));
        Assert.True(DocumentsApi.Has(text, "207"));
        Assert.True(DocumentsApi.Has(text, "301"));
        Assert.True(DocumentsApi.Has(text, "غرفة النوم"));
        Assert.True(DocumentsApi.Has(text, "خارج الحدود"));

        var cancelled = await SurveysApi.ActionOkAsync(owner, survey, "cancel");
        var refused = await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(cancelled));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Survey.Cancelled", await SurveysApi.CodeOf(refused));
    }

    [Fact]
    public async Task S21_15b_a_submitted_sheet_has_no_draft_mark_and_a_converted_one_names_its_quote_and_has_no_prices()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening("الصالة", 100, 230, productId: plain, color: "oak"));
        var submittedText = DocumentsApi.PdfText(await (await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(submitted))).Content.ReadAsByteArrayAsync());

        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var convertedText = DocumentsApi.PdfText(await (await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(submitted))).Content.ReadAsByteArrayAsync());

        Assert.False(DocumentsApi.Has(submittedText, "مسودة"));
        Assert.True(DocumentsApi.Has(convertedText, body.GetProperty("quotes")[0].GetProperty("no").GetString()!));
        Assert.False(DocumentsApi.Has(convertedText, "د.ك"));
        Assert.False(DocumentsApi.Has(convertedText, "KWD"));
    }

    [Fact]
    public async Task S21_16_an_unknown_language_is_400_and_english_gives_an_english_sheet()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([SurveysApi.Opening("Living room", 120, 220)]));

        var french = await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(survey), "fr");
        var english = await SurveysApi.PdfAsync(owner, SurveysApi.IdOf(survey), "en");
        var text = DocumentsApi.PdfText(await english.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.BadRequest, french.StatusCode);
        Assert.Equal("Document.InvalidLang", await SurveysApi.CodeOf(french));
        Assert.Equal(HttpStatusCode.OK, english.StatusCode);
        Assert.Contains("Site survey", text, StringComparison.Ordinal);
        Assert.Contains("DRAFT", text, StringComparison.Ordinal);
        Assert.Contains("Living room", text, StringComparison.Ordinal);
        Assert.Contains("120", text, StringComparison.Ordinal);
    }
}
